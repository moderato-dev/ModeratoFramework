using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Http;
using Moderato.Messaging;
using Moderato.Migrations;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;
using Payments.Application.Contracts;
using Payments.Domain.Shared;
using Payments.Infrastructure.FakePsp;
using Reservations.Application.Contracts.Orders;
using Ticketing.Host;
using Ticketing.Host.Seeding;
using Ticketing.Migrator;

namespace Payments.IntegrationTests.Fixtures;

public sealed class PaymentsApi(
    TestSqlServer sqlServer
) : ApiFixture<Program>(sqlServer)
{
    public const string Acme = "0193f000-0000-7000-8000-000000000001";
    public const string Globex = "0193f000-0000-7000-8000-000000000002";
    public const string WebhookSecret = "payments-tests-webhook-secret";

    protected override string ConnectionStringName => PaymentsNames.ConnectionStringName;
    public FakePspServer Psp { get; } = new();
    public ScriptedPayableOrders Orders => Factory.Services.GetRequiredService<ScriptedPayableOrders>();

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
        .WithSetting(
            ConfigurationPath.Combine(FakePspOptions.Section, nameof(FakePspOptions.WebhookSecret)),
            WebhookSecret)
        .WithSetting(
            ConfigurationPath.Combine(FakePspOptions.Section, nameof(FakePspOptions.ReturnUrl)),
            "https://ticketing.test/booking/orders/{orderId}")
        .WithSetting(
            ConfigurationPath.Combine(
                ModeratoHttpClientOptions.SectionName,
                FakePspClient.ClientName,
                nameof(ModeratoHttpClientOptions.AttemptTimeout)),
            "00:00:00.200")
        .ConfigureServices(services =>
        {
            services.AddHttpClient(FakePspClient.ClientName).ConfigurePrimaryHttpMessageHandler(() => Psp);
            services.AddSingleton<ScriptedPayableOrders>();
            services.AddScoped<IPayableOrders>(provider => provider.GetRequiredService<ScriptedPayableOrders>());
        });

    public HttpClient Client(string tenant, string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).InTenant(tenant).WithPermissions(permissions));

    public HttpClient Customer(string userId = "customer-1", string tenant = Acme) => Client(tenant, userId);

    public HttpClient BackOffice(string tenant = Acme) =>
        Client(tenant, $"office@{tenant}", [.. PaymentsPermissions.All]);
}
