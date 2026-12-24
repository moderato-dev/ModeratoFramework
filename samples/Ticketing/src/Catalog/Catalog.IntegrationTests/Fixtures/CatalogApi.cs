using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared;
using Catalog.Infrastructure.Database.Performances;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging;
using Moderato.Messaging.InProcess;
using Moderato.Migrations;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;
using Ticketing.Host;
using Ticketing.Host.Seeding;
using Ticketing.Migrator;

namespace Catalog.IntegrationTests.Fixtures;

public sealed class CatalogApi(
    TestSqlServer sqlServer
) : ApiFixture<Program>(sqlServer)
{
    public const string Acme = "0193f000-0000-7000-8000-000000000001";
    public const string Globex = "0193f000-0000-7000-8000-000000000002";
    public const string ProbeModule = "catalogProbe";

    protected override string ConnectionStringName => CatalogNames.ConnectionStringName;
    public CatalogEventsProbe Probe => Factory.Services.GetRequiredService<CatalogEventsProbe>();
    public ConcurrentWrites ConcurrentWrites => Factory.Services.GetRequiredService<ConcurrentWrites>();

    public AsyncServiceScope TenantScope(string tenant)
    {
        var scope = Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(tenant, null));
        return scope;
    }

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await DemoData.CreateTenantsAsync(Services, CancellationToken.None);
    }

    protected override IReadOnlyCollection<string> OtherConnectionStringNames =>
        [HostSettings.DefaultConnectionStringName];

    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken) =>
        ModeratoMigrator.MigrateAsync(
            MigrationConfiguration(connectionString),
            DatabaseMigrations.Configure,
            cancellationToken);

    protected override void ConfigureFactory(ModeratoWebApplicationFactory<Program> factory) => factory
        .WithSetting("environment", "Testing")
        .WithSetting(
            ConfigurationPath.Combine(OutboxRelayOptions.SectionName, nameof(OutboxRelayOptions.IsEnabled)),
            "false")
        .WithSetting(
            ConfigurationPath.Combine(WebHostOptions.Section, nameof(WebHostOptions.IsJobsWorkerEnabled)),
            "false")
        // Payments runs in the same host: it does not start without its secret.
        .WithSetting(HostSettings.FakePspWebhookSecretKey, "unused-by-these-tests")
        .ConfigureServices(services =>
        {
            services.AddSingleton<CatalogEventsProbe>();
            services.AddMessaging(ProbeModule, messaging => messaging
                .On<PerformancePutOnSaleIntegrationEvent>().HandleWith<CatalogEventsProbeHandler>()
                .On<PerformanceCancelledIntegrationEvent>().HandleWith<CatalogEventsProbeHandler>()
                .On<PerformanceCompletedIntegrationEvent>().HandleWith<CatalogEventsProbeHandler>()
                .UseInMemoryStores());

            services.AddSingleton<ConcurrentWrites>();
            services.AddScoped<PerformanceRepository>();
            services.AddScoped<IPerformanceRepository, InterleavingPerformanceRepository>();
        });

    public HttpClient Client(string tenant, string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).InTenant(tenant).WithPermissions(permissions));

    public HttpClient Manager(string tenant = Acme) => Client(tenant, $"manager@{tenant}", [.. CatalogPermissions.All]);
    public HttpClient Reader(string tenant = Acme) => Client(tenant, $"reader@{tenant}", CatalogPermissions.Read);
}
