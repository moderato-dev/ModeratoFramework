using Catalog.Application.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging;
using Moderato.Migrations;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;
using Reservations.Application.Contracts;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared;
using Reservations.Infrastructure.Database.DiscountCodes;
using Reservations.Infrastructure.Database.Seatings;
using Ticketing.Host;
using Ticketing.Host.Seeding;
using Ticketing.Migrator;

namespace Reservations.IntegrationTests.Fixtures;

public sealed class ReservationsApi(
    TestSqlServer sqlServer
) : ApiFixture<Program>(sqlServer)
{
    public const string Acme = "0193f000-0000-7000-8000-000000000001";
    public const string Globex = "0193f000-0000-7000-8000-000000000002";

    protected override string ConnectionStringName => ReservationsNames.ConnectionStringName;
    public ConcurrentHolds ConcurrentHolds => Factory.Services.GetRequiredService<ConcurrentHolds>();
    public ConcurrentCodes ConcurrentCodes => Factory.Services.GetRequiredService<ConcurrentCodes>();

    public AsyncServiceScope TenantScope(string tenant = Acme)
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
            services.AddSingleton<ConcurrentHolds>();
            services.AddScoped<SeatingRepository>();
            services.AddScoped<ISeatingRepository, InterleavingSeatingRepository>();
            services.AddSingleton<ConcurrentCodes>();
            services.AddScoped<DiscountCodeRepository>();
            services.AddScoped<IDiscountCodeRepository, InterleavingDiscountCodeRepository>();
            // Payments (same host) opens a PSP session on every checkout: the in-memory PSP, not psp.example.com.
            services.AddHttpClient("fake-psp").ConfigurePrimaryHttpMessageHandler(() => Psp);
        });

    public global::Payments.IntegrationTests.Fixtures.FakePspServer Psp { get; } = new();

    public HttpClient Client(string tenant, string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).InTenant(tenant).WithPermissions(permissions));

    public HttpClient Customer(string userId = "customer-1", string tenant = Acme) =>
        Client(tenant, userId, ReservationsPermissions.OrdersPlace);

    public HttpClient BackOffice(string tenant = Acme) =>
        Client(tenant, $"office@{tenant}", ReservationsPermissions.OrdersManage);

    public HttpClient Reader(string tenant = Acme) => Client(tenant, $"reader@{tenant}", ReservationsPermissions.Read);

    public HttpClient Marketing(string tenant = Acme) =>
        Client(tenant, $"marketing@{tenant}", ReservationsPermissions.DiscountsManage);

    public HttpClient Programmer(string tenant = Acme) =>
        Client(tenant, $"programmer@{tenant}", [.. CatalogPermissions.All]);
}
