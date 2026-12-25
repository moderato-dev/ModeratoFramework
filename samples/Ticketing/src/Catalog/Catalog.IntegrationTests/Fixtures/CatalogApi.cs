using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Performances;
using Catalog.Application.Contracts.Venues;
using Catalog.Database.Migrations;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared;
using Catalog.Infrastructure.Database.Performances;
using Catalog.Module;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Units;
using Moderato.Messaging;
using Moderato.Messaging.InProcess;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;
using Moderato.Testing.Integration.Mcp;

namespace Catalog.IntegrationTests.Fixtures;

public sealed class CatalogApi(
    TestSqlServer sqlServer
) : ModuleFixture<CatalogModule>(sqlServer)
{
    public const string Acme = "0193f000-0000-7000-8000-000000000001";
    public const string Globex = "0193f000-0000-7000-8000-000000000002";
    public const string ProbeModule = "catalogProbe";

    protected override string ConnectionStringName => CatalogNames.ConnectionStringName;
    public CatalogEventsProbe Probe => Services.GetRequiredService<CatalogEventsProbe>();
    public ConcurrentWrites ConcurrentWrites => Services.GetRequiredService<ConcurrentWrites>();

    public AsyncServiceScope TenantScope(string tenant)
    {
        var scope = Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(tenant, null));
        return scope;
    }

    // As the host: a module host without it cannot build the DbContext.
    public static void AddUnitResolution(IServiceCollection services) =>
        services.AddModeratoUnitResolution(units => units
            .UsePath<Venue>("/v/{venue}")
            .ListWith<Venue>(CatalogPermissions.Read));

    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        CatalogMigrations.MigrateUp(connectionString);
        return Task.CompletedTask;
    }

    protected override void ConfigureHost(ModuleHostBuilder builder) => builder
        .WithTenants(Acme, Globex)
        .WithCultures("en", "nl")
        .WithMcp()
        .ConfigureServices(services =>
        {
            AddUnitResolution(services);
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
