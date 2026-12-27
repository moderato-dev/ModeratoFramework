using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Auditing.Primitives;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Files.Abstractions;
using Moderato.Files.AspNetCore;
using Moderato.Messaging;
using Moderato.Modularity;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.EntityFrameworkCore;

namespace Moderato.Files.EntityFrameworkCore.Tests.Fixtures;

public sealed class EventRow
{
    public long Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public Guid? FloorplanId { get; set; }
}

public sealed class EventsDbContext(
    DbContextOptions<EventsDbContext> options,
    ITenantContext tenantContext
) : DbContext(options),
    ITenantIsolatedDbContext
{
    public DbSet<EventRow> Events => Set<EventRow>();

    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(EventsModule.ModuleName);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyModeratoFiles();
        modelBuilder.Entity<EventRow>(row =>
        {
            row.ToTable("Events");
            row.Property(r => r.Name).HasMaxLength(200);
            row.IsTenantOwned();
        });
    }
}

public static class EventFiles
{
    public static readonly FileUpload Floorplan = new("events.floorplan")
    {
        Container = "documents",
        Folder = "floorplans",
        MaxSize = 1.Kilobytes,
        Types = [FileType.Pdf, FileType.Png],
    };

    public static readonly FileUpload Photo = new("events.photo")
    {
        Container = "documents",
        Folder = "photos",
        MaxSize = 100.Kilobytes,
        Types = [FileType.Webp],
        Variants = [new FileVariant("thumbnail", 8, 8), new FileVariant("card", 24, 24)],
    };

    public static readonly FileUpload Recording = new("events.recording")
    {
        Container = "documents",
        Folder = "recordings",
        MaxSize = 1.Gigabytes,
        Types = [new FileType("video/mp4", "mp4")],
        Transfer = FileTransfer.DirectToStorage,
    };

    public static FileOwner OwnerOf(long eventId) => FileOwner.Of("event", eventId);
}

public sealed class EventsModule : IModule, IModuleWithEndpoints
{
    public const string ModuleName = "events";

    public const string CreateScript =
        "CREATE TABLE events.Events (Id bigint IDENTITY NOT NULL PRIMARY KEY, Name nvarchar(200) NOT NULL, "
        + "FloorplanId uniqueidentifier NULL, TenantId uniqueidentifier NOT NULL);";

    public string Name => ModuleName;

    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        var isCentral = configuration["Test:Central"] == "True";
        var onDelete = configuration["Test:KeepFiles"] == "True" ? OwnerDeletion.KeepFiles : OwnerDeletion.DeleteFiles;
        services.AddDbContext<EventsDbContext>((provider, options) => options
            .UseSqlServer(configuration.GetConnectionString("app"))
            .UseTenantIsolation()
            .AddInterceptors(provider.GetRequiredService<BrokenSaves>()));
        services.AddAuditPolicy(
            ModuleName,
            AuditLevel.Basic,
            audit => audit.Entity("event", Enum.Parse<AuditLevel>(configuration["Test:EventAuditLevel"] ?? "Basic")));
        services.AddMessaging(ModuleName, m =>
        {
            m.UseEntityFrameworkOutbox<EventsDbContext>()
                .UseEntityFrameworkAuditing<EventsDbContext>(audit => audit.Entity<EventRow>("event", row => row.Id))
                .UseEntityFrameworkFiles<EventsDbContext>(files => files
                    .StoredIn(isCentral ? FilesModule.ModuleName : ModuleName)
                    .Upload(EventFiles.Floorplan)
                    .Upload(EventFiles.Photo)
                    .Upload(EventFiles.Recording)
                    .Owner<EventRow>("event", row => row.Id, onDelete));
            if (!isCentral)
                m.HostEntityFrameworkFiles<EventsDbContext>();
            m.SubscribesAs<AuditRecordedIntegrationEvent, CaptureAudit>(
                AuditRecordedIntegrationEvent.MessageTypeOf(ModuleName));
        });
    }

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        app.MapFileUpload("/floorplan/upload", EventFiles.Floorplan).RequireAuthorization();
        app.MapFileUpload("/photo/upload", EventFiles.Photo).RequireAuthorization();
        app.MapPost("/photo", CreateWithPhotoAsync).RequireAuthorization();
        app.MapGet("/{id:long}/photo/{variant}", DownloadPhotoAsync).RequireAuthorization();
        app.MapFileUpload("/recording/upload", EventFiles.Recording).RequireAuthorization();
        app.MapPost("/", CreateAsync).RequireAuthorization();
        app.MapDelete("/{id:long}", DeleteAsync).RequireAuthorization();
        app.MapDelete("/{id:long}/floorplan", RemoveFloorplanAsync).RequireAuthorization();
        app.MapGet("/{id:long}/floorplan", DownloadAsync).RequireAuthorization();
    }

    private static async Task<IResult> CreateAsync(
        [FromQuery] Guid floorplanId,
        [FromServices] EventsDbContext db,
        [FromKeyedServices(ModuleName)] IFiles files,
        CancellationToken cancellationToken)
    {
        var row = new EventRow { Name = "Jazz", FloorplanId = floorplanId };
        db.Events.Add(row);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        var pickedUp = await files.PickUpAsync(
            EventFiles.Floorplan,
            floorplanId,
            EventFiles.OwnerOf(row.Id),
            cancellationToken);
        if (pickedUp.IsFailure)
            return Problems.From(pickedUp.Error);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return TypedResults.Ok(row.Id);
    }

    private static async Task<IResult> CreateWithPhotoAsync(
        [FromQuery] Guid photoId,
        [FromServices] EventsDbContext db,
        [FromKeyedServices(ModuleName)] IFiles files,
        CancellationToken cancellationToken)
    {
        var row = new EventRow { Name = "Jazz" };
        db.Events.Add(row);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        var pickedUp = await files.PickUpAsync(
            EventFiles.Photo,
            photoId,
            EventFiles.OwnerOf(row.Id),
            cancellationToken);
        if (pickedUp.IsFailure)
            return Problems.From(pickedUp.Error);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return TypedResults.Ok(row.Id);
    }

    private static async Task<FileDownloadResult> DownloadPhotoAsync(
        long id,
        string variant,
        [FromQuery] Guid fileId,
        [FromKeyedServices(ModuleName)] IFiles files,
        CancellationToken cancellationToken) =>
        await files.DownloadVariantAsync(EventFiles.OwnerOf(id), fileId, variant, cancellationToken).ToFileResult();

    private static async Task DeleteAsync(
        long id,
        [FromServices] EventsDbContext db,
        CancellationToken cancellationToken)
    {
        db.Events.Remove(await db.Events.SingleAsync(row => row.Id == id, cancellationToken));
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task RemoveFloorplanAsync(
        long id,
        [FromServices] EventsDbContext db,
        [FromKeyedServices(ModuleName)] IFiles files,
        CancellationToken cancellationToken)
    {
        var row = await db.Events.SingleAsync(row => row.Id == id, cancellationToken);
        files.Remove(EventFiles.OwnerOf(id), row.FloorplanId!.Value);
        row.FloorplanId = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task<FileDownloadResult> DownloadAsync(
        long id,
        [FromServices] EventsDbContext db,
        [FromKeyedServices(ModuleName)] IFiles files,
        CancellationToken cancellationToken)
    {
        var fileId = await db.Events.Where(row => row.Id == id).Select(row => row.FloorplanId)
            .SingleOrDefaultAsync(cancellationToken);
        return await files.DownloadAsync(EventFiles.OwnerOf(id), fileId ?? Guid.Empty, cancellationToken)
            .ToFileResult();
    }
}
