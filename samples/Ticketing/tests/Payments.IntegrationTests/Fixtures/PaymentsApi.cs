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
using Ticketing.Migrator;

namespace Payments.IntegrationTests.Fixtures;

/// <summary>
/// The host on its own migrated database (one per test class), in environment <c>Testing</c> (the production rules),
/// with the relay and the job worker off (tests run them), the real FakePsp adapter over an in-memory PSP
/// (<see cref="FakePspServer"/>), and Reservations' <see cref="IPayableOrders"/> scripted per test.
/// </summary>
public sealed class PaymentsApi(
    TestSqlServer sqlServer
) : ApiFixture<Program>(sqlServer)
{
    /// <summary>The tenant the tests act in (the host's configuration lists it).</summary>
    public const string Acme = "acme-events";

    /// <summary>The other tenant: its data must not exist for <see cref="Acme"/> (404).</summary>
    public const string Globex = "globex-live";

    /// <summary>The secret the PSP signs notifications with (configured for this host only).</summary>
    public const string WebhookSecret = "payments-tests-webhook-secret";

    protected override string ConnectionStringName => PaymentsNames.ConnectionStringName;

    /// <summary>The PSP behind the adapter.</summary>
    public FakePspServer Psp { get; } = new();

    /// <summary>Reservations' orders as Payments reads them.</summary>
    public ScriptedPayableOrders Orders => Factory.Services.GetRequiredService<ScriptedPayableOrders>();

    /// <summary>A scope of <paramref name="tenant"/>, as a subscriber would run.</summary>
    public AsyncServiceScope TenantScope(string tenant = Acme)
    {
        var scope = Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.From(tenant));
        return scope;
    }

    /// <summary>
    /// Every database of the host, as the deploy step (Ticketing.Migrator) does (the host installs every module).
    /// </summary>
    protected override IReadOnlyCollection<string> OtherConnectionStringNames =>
        [HostSettings.DefaultConnectionStringName, HostSettings.AuditConnectionStringName];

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

    /// <summary>
    /// A client of <paramref name="tenant"/> with <paramref name="permissions"/>, as user <paramref name="userId"/>.
    /// </summary>
    public HttpClient Client(string tenant, string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).InTenant(tenant).WithPermissions(permissions));

    /// <summary>
    /// A customer of <paramref name="tenant"/> (no Payments permission: their own orders' payments only).
    /// </summary>
    public HttpClient Customer(string userId = "customer-1", string tenant = Acme) => Client(tenant, userId);

    /// <summary>The back office of <paramref name="tenant"/>: reads and refunds every payment.</summary>
    public HttpClient BackOffice(string tenant = Acme) =>
        Client(tenant, $"office@{tenant}", [.. PaymentsPermissions.All]);
}
