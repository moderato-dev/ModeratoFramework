using Catalog.Application.Contracts.Performances;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Modules.Settings;
using Moderato.Modules.Settings.Migrations;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;
using Reservations.Application.Contracts;
using Reservations.Database.Migrations;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared;
using Reservations.Infrastructure.Database.DiscountCodes;
using Reservations.Infrastructure.Database.Seatings;
using Reservations.Module;

namespace Reservations.IntegrationTests.Fixtures;

public sealed class ReservationsApi(
    TestSqlServer sqlServer
) : ModuleFixture<ReservationsModule>(sqlServer)
{
    public const string Acme = "0193f000-0000-7000-8000-000000000001";
    public const string Globex = "0193f000-0000-7000-8000-000000000002";

    protected override string ConnectionStringName => ReservationsNames.ConnectionStringName;
    public ScriptedCatalog Catalog { get; } = new();
    public ConcurrentHolds ConcurrentHolds => Services.GetRequiredService<ConcurrentHolds>();
    public ConcurrentCodes ConcurrentCodes => Services.GetRequiredService<ConcurrentCodes>();

    public AsyncServiceScope TenantScope(string tenant = Acme)
    {
        var scope = Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(tenant, null));
        return scope;
    }

    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        ReservationsMigrations.MigrateUp(connectionString);
        SettingsMigrations.MigrateUp(connectionString);
        return Task.CompletedTask;
    }

    protected override void ConfigureHost(ModuleHostBuilder builder) => builder
        .WithTenants(Acme, Globex)
        .WithCultures("en", "nl")
        .ConfigureHost(host => host.AddSettingsModule( // stores the order settings admins change
            settings => settings.UseSqlServerConnectionString(
                ReservationsNames.ConnectionStringName,
                fallbackName: ReservationsNames.DefaultConnectionStringName)))
        .ConfigureServices(services =>
        {
            services.AddSingleton(Catalog);
            services.AddScoped<ICatalogPerformances, ScriptedCatalogPerformances>();
            services.AddSingleton<ConcurrentHolds>();
            services.AddScoped<SeatingRepository>();
            services.AddScoped<ISeatingRepository, InterleavingSeatingRepository>();
            services.AddSingleton<ConcurrentCodes>();
            services.AddScoped<DiscountCodeRepository>();
            services.AddScoped<IDiscountCodeRepository, InterleavingDiscountCodeRepository>();
        });

    public HttpClient Client(string tenant, string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).InTenant(tenant).WithPermissions(permissions));

    public HttpClient Customer(string userId = "customer-1", string tenant = Acme) =>
        Client(tenant, userId, ReservationsPermissions.OrdersPlace);

    public HttpClient BackOffice(string tenant = Acme) =>
        Client(tenant, $"office@{tenant}", ReservationsPermissions.OrdersManage);

    public HttpClient Reader(string tenant = Acme) => Client(tenant, $"reader@{tenant}", ReservationsPermissions.Read);

    public HttpClient Marketing(string tenant = Acme) =>
        Client(tenant, $"marketing@{tenant}", ReservationsPermissions.DiscountsManage);
}
