using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Auditing;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.MultiTenancy;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;
using Moderato.Messaging.Abstractions;
using Moderato.Modularity;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Modules.Audit.Tests.Fixtures;

public sealed class NoteRow
{
    public long Id { get; set; }

    public string Text { get; set; } = string.Empty;
}

public sealed class NotesDbContext(
    DbContextOptions<NotesDbContext> options,
    ITenantContext tenantContext
) : DbContext(options),
    ITenantIsolatedDbContext
{
    public DbSet<NoteRow> Notes => Set<NoteRow>();

    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(NotesModule.ModuleName);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.Entity<NoteRow>(note =>
        {
            note.ToTable("Notes");
            note.Property(n => n.Text).HasMaxLength(200);
            note.IsTenantOwned();
            note.HasAuditColumns();
        });
    }
}

internal sealed class WriteNoteEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/notes", WriteAsync).RequireAuthorization().Audited("audit.notes.written");

    private static async Task<NoContent> WriteAsync(
        [FromQuery] string text,
        [FromServices] NotesDbContext db,
        [FromServices] IAuditScopeFactory scopes,
        [FromKeyedServices(NotesModule.ModuleName)] IOutbox outbox,
        CancellationToken cancellationToken)
    {
        scopes.Current!.Extend("aiModel", "large");
        db.Notes.Add(new NoteRow { Text = text });
        outbox.Publish(new NoteWritten(text), null);
        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.NoContent();
    }
}

public sealed record NoteWritten(string Text) : IIntegrationEvent<NoteWritten>
{
    public static string MessageType => "notes.note-written.v1";
}

public sealed class CopyNote(
    NotesDbContext db
) : IIntegrationEventHandler<NoteWritten>
{
    public async Task<MessageOutcome> HandleAsync(
        NoteWritten integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        db.Notes.Add(new NoteRow { Text = $"Copy of {integrationEvent.Text}" });
        await db.SaveChangesAsync(cancellationToken);
        return MessageOutcome.Handled;
    }
}

public sealed class NotesModule : IModule, IModuleWithEndpoints
{
    public const string ModuleName = "notes";

    public const string ConnectionStringName = "app";

    public const string CreateScript = """
        CREATE TABLE notes.Notes (
            Id bigint IDENTITY NOT NULL PRIMARY KEY, Text nvarchar(200) NOT NULL, TenantId uniqueidentifier NOT NULL,
            CreatedAt datetimeoffset NOT NULL, CreatedBy nvarchar(128) NULL, ChangedAt datetimeoffset NOT NULL, ChangedBy nvarchar(128) NULL);
        """;

    public string Name => ModuleName;

    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        services.AddDbContext<NotesDbContext>(options => options.UseSqlServer(connectionString).UseTenantIsolation());
        services.AddAuditPolicy(ModuleName, AuditLevel.Full);
        services.AddMessaging(ModuleName, m => m
            .Publishes<NoteWritten>()
            .On<NoteWritten>().HandleWith<CopyNote>()
            .UseEntityFrameworkOutbox<NotesDbContext>()
            .UseEntityFrameworkAuditing<NotesDbContext>(audit => audit.Entity<NoteRow>("note", note => note.Id)));
    }

    public void MapEndpoints(IEndpointRouteBuilder app) => app.Map<WriteNoteEndpoint>();
}
