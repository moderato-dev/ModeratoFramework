using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared;
using Catalog.Infrastructure.Database.Performances;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Jobs.InMemory;
using Moderato.Messaging;
using Moderato.Messaging.InProcess;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Testing.Integration;
using Ticketing.Host;
using Ticketing.Host.Migrations;

namespace Catalog.IntegrationTests.Fixtures;

/// <summary>
/// The host on its own migrated database (one per test class), in environment <c>Testing</c> (the production rules: no
/// exception details, idempotency stores required), with the relay and the job worker off (tests run them), a probe that
/// subscribes to Catalog's integration events like another module would, and deterministic concurrent writes.
/// </summary>
public sealed class CatalogApi(TestSqlServer sqlServer) : ApiFixture<Program>(sqlServer)
{
    /// <summary>The tenant the tests act in (the host's configuration lists it).</summary>
    public const string Acme = "acme-events";

    /// <summary>The other tenant: its data must not exist for <see cref="Acme"/> (404).</summary>
    public const string Globex = "globex-live";

    /// <summary>The module name of the probe that subscribes to Catalog's events.</summary>
    public const string ProbeModule = "catalogProbe";

    protected override string ConnectionStringName => CatalogNames.ConnectionStringName;

    /// <summary>The events the probe received.</summary>
    public CatalogEventsProbe Probe => Factory.Services.GetRequiredService<CatalogEventsProbe>();

    /// <summary>The in-memory jobs (worker off): <c>Jobs.AdvanceAsync(span, Time.Advance, ct)</c> runs what falls due.</summary>
    public InMemoryJobs Jobs => Factory.Services.GetRequiredService<InMemoryJobs>();

    /// <summary>Saves a concurrent change between a use case's load and save of a performance (409 scenario).</summary>
    public ConcurrentWrites ConcurrentWrites => Factory.Services.GetRequiredService<ConcurrentWrites>();

    /// <summary>Delivers every module's outbox to its subscribers, once (the relay is off in tests).</summary>
    /// <param name="cancellationToken">Cancels the relay.</param>
    /// <returns>A task.</returns>
    public Task RelayAsync(CancellationToken cancellationToken) =>
        Factory.Services.GetRequiredService<OutboxRelay>().RelayOnceAsync(cancellationToken);

    /// <summary>A scope of <paramref name="tenant"/>, as a subscriber or another module's handler would run.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <returns>The scope.</returns>
    public AsyncServiceScope TenantScope(string tenant)
    {
        var scope = Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(new TenantId(tenant));
        return scope;
    }

    /// <summary>
    /// Every database of the host, as the deploy step's `migrate` does: the host installs every module (their jobs and
    /// subscribers run here too), so every module's tables must exist, not only this module's.
    /// </summary>
    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken) =>
        DatabaseMigrations.RunAsync(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [$"ConnectionStrings:{HostSettings.DefaultConnectionStringName}"] = connectionString })
            .Build(), cancellationToken);

    protected override void ConfigureFactory(ModeratoWebApplicationFactory<Program> factory) => factory
        .WithSetting("environment", "Testing")
        .WithConnectionString(HostSettings.DefaultConnectionStringName, Database.ConnectionString)
        .WithConnectionString(HostSettings.AuditConnectionStringName, Database.ConnectionString)
        .WithSetting("Moderato:Messaging:Relay:IsEnabled", "false")
        .WithSetting(HostSettings.IsJobsWorkerEnabled, "false")
        .ConfigureServices(services =>
        {
            services.AddSingleton<CatalogEventsProbe>();
            services.AddMessaging(ProbeModule, messaging => messaging
                .Subscribes<PerformancePutOnSaleIntegrationEvent, CatalogEventsProbeHandler>(CatalogMessageTypes.PerformancePutOnSale)
                .Subscribes<PerformanceCancelledIntegrationEvent, CatalogEventsProbeHandler>(CatalogMessageTypes.PerformanceCancelled)
                .Subscribes<PerformanceCompletedIntegrationEvent, CatalogEventsProbeHandler>(CatalogMessageTypes.PerformanceCompleted)
                .UseInMemoryStores());

            services.AddSingleton<ConcurrentWrites>();
            services.AddScoped<PerformanceRepository>();
            services.AddScoped<IPerformanceRepository, InterleavingPerformanceRepository>();
        });

    /// <summary>A client of <paramref name="tenant"/> with <paramref name="permissions"/>, as user <paramref name="userId"/>.</summary>
    public HttpClient Client(string tenant, string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).InTenant(tenant).WithPermissions(permissions));

    /// <summary>A user of <paramref name="tenant"/> with every Catalog permission.</summary>
    public HttpClient Manager(string tenant = Acme) => Client(tenant, $"manager@{tenant}", [.. CatalogPermissions.All]);

    /// <summary>A user of <paramref name="tenant"/> who may only read.</summary>
    public HttpClient Reader(string tenant = Acme) => Client(tenant, $"reader@{tenant}", CatalogPermissions.Read);
}
