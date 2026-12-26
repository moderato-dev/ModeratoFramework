using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Auditing.Primitives;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;
using Moderato.Messaging.Abstractions;
using Moderato.Modularity;

namespace Moderato.Files.EntityFrameworkCore.Tests.Fixtures;

public sealed class FilesDbContext(
    DbContextOptions<FilesDbContext> options
) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(FilesModule.ModuleName);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyModeratoFiles();
    }
}

/// <summary>A central module that keeps the files of others.</summary>
public sealed class FilesModule : IModule
{
    public const string ModuleName = "files";

    public string Name => ModuleName;

    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<FilesDbContext>(
            options => options.UseSqlServer(configuration.GetConnectionString("app")));
        services.AddMessaging(ModuleName, m => m
            .UseEntityFrameworkOutbox<FilesDbContext>()
            .UseEntityFrameworkAuditing<FilesDbContext>(_ => { })
            .HostEntityFrameworkFiles<FilesDbContext>(EventsModule.ModuleName)
            .SubscribesAs<AuditRecordedIntegrationEvent, CaptureAudit>(
                AuditRecordedIntegrationEvent.MessageTypeOf(ModuleName)));
    }
}

public sealed class AuditTrail
{
    public ConcurrentQueue<AuditRecordedIntegrationEvent> Records { get; } = [];
}

public sealed class CaptureAudit(
    AuditTrail trail
) : IIntegrationEventHandler<AuditRecordedIntegrationEvent>
{
    public Task<MessageOutcome> HandleAsync(
        AuditRecordedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        trail.Records.Enqueue(integrationEvent);
        return Task.FromResult(MessageOutcome.Handled);
    }
}

public sealed class BrokenSaves : SaveChangesInterceptor
{
    public bool IsOn { get; set; }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default) =>
        IsOn ? throw new InvalidOperationException("The database is down.") : ValueTask.FromResult(result);
}
