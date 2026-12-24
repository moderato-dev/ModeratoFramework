using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Moderato.Auditing;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Context;
using Moderato.EntityFrameworkCore.Auditing.Tests.Fixtures;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;
using Moderato.Messaging.Abstractions;
using Moderato.Messaging.InProcess;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.EntityFrameworkCore.Auditing.Tests;

/// <summary>
/// The contract for the central audit module, end to end: a module's change → its outbox → relay → a subscriber of
/// <c>&lt;module&gt;.audit-recorded.v1</c> that reads the payload as <see cref="AuditRecordedIntegrationEvent"/>.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class DeliveringAuditRecordsToTheAuditModule(
    BankingDatabase database
) : IClassFixture<BankingDatabase>,
    IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));
    private IHost? _host;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        if (_host is null)
            return;

        await _host.StopAsync(CancellationToken.None);
        _host.Dispose();
    }

    [Fact]
    public async Task Hands_the_audit_module_the_record_with_the_publishers_user_and_scope()
    {
        await database.Database.ResetAsync(cancellationToken: Token);
        var services = await StartAsync();
        AuditScopeId scopeId;
        using (var action = services.GetRequiredService<IAuditScopeFactory>().Begin("audit.notes.written"))
        {
            scopeId = action.Id;
            await using var request = services.CreateAsyncScope();
            request.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set("user-42");
            var db = request.ServiceProvider.GetRequiredService<BankingDbContext>();
            db.Notes.Add(new NoteRow { Id = Guid.CreateVersion7(_time.GetUtcNow()), Text = "Hello" });
            await db.SaveChangesAsync(Token);
        }

        await services.GetRequiredService<OutboxRelay>().RelayOnceAsync(Token);

        var received = Assert.Single(services.GetRequiredService<AuditModuleProbe>().Received);
        Assert.Equal(
            ("banking", "note", AuditAction.Created, "user-42", (Guid?)Guid.Parse(TestTenants.Acme), scopeId),
            (
                received.Record.ModuleName,
                received.Record.EntityType,
                received.Record.Action,
                received.Record.UserId,
                received.Record.TenantId,
                received.Record.ScopeId));
        Assert.Equal("user-42", received.TriggeredByUserId);
    }

    private async Task<IServiceProvider> StartAsync()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Services.AddSingleton<TimeProvider>(_time);
        builder.Services.AddSingleton(new AuditModuleProbe());
        builder.Services.AddScoped<ITenantContext>(_ => new FakeTenantContext(TestTenants.Acme));
        builder.Services.AddDbContext<BankingDbContext>(options => options.UseSqlServer(database.ConnectionString));
        builder.Services.AddModeratoAuditing();
        builder.Services.AddMessaging("banking", m => m
            .UseEntityFrameworkOutbox<BankingDbContext>()
            .UseEntityFrameworkAuditing<BankingDbContext>(audit => audit.Entity<NoteRow>("note", note => note.Id)));
        builder.Services.AddMessaging("audit", m => m
            .SubscribesAs<AuditRecordedIntegrationEvent, StoreAuditRecord>(
                AuditRecordedIntegrationEvent.MessageTypeOf("banking"))
            .UseInMemoryStores());
        builder.AddModeratoMessaging(m => m.UseInProcess().ConfigureRelay(options => options.IsEnabled = false));
        _host = builder.Build();
        await _host.StartAsync(Token);
        return _host.Services;
    }
}

/// <summary>What the audit module's handler received.</summary>
public sealed class AuditModuleProbe
{
    private readonly ConcurrentQueue<(AuditRecord Record, string? TriggeredByUserId)> _received = new();

    public IReadOnlyList<(AuditRecord Record, string? TriggeredByUserId)> Received => [.. _received];

    public void Add(AuditRecord record, string? triggeredByUserId) =>
        _received.Enqueue((record, triggeredByUserId));
}

/// <summary>Stands in for the central audit module's handler (built later in <c>Moderato.Modules.Audit</c>).</summary>
public sealed class StoreAuditRecord(
    AuditModuleProbe probe,
    ICurrentUser user
) : IIntegrationEventHandler<AuditRecordedIntegrationEvent>
{
    public Task<MessageOutcome> HandleAsync(
        AuditRecordedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        probe.Add(integrationEvent.ToAuditRecord(), user.TriggeredByUserId);
        return Task.FromResult(MessageOutcome.Handled);
    }
}
