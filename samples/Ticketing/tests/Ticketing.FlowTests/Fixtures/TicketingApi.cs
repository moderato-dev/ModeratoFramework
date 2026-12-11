using Catalog.Application.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Jobs.InMemory;
using Moderato.Messaging;
using Moderato.Testing.Integration;
using Payments.Application.Contracts;
using Payments.Domain.Shared;
using Payments.Infrastructure.FakePsp;
using Payments.IntegrationTests.Fixtures;
using Reservations.Application.Contracts;
using Ticketing.Host;
using Ticketing.Host.Migrations;

namespace Ticketing.FlowTests.Fixtures;

/// <summary>
/// The whole host (Catalog, Reservations, Payments, audit) on its own migrated database, in environment <c>Testing</c>, with the
/// PSP in memory behind the real FakePsp adapter. This fixture: in-process transport and in-memory jobs, relay and worker off, so
/// <see cref="SettleAsync"/> runs them by hand on the fake clock. <c>ServiceBusTicketingApi</c> runs the same flows on the
/// Azure Service Bus emulator and Hangfire.
/// </summary>
public class TicketingApi(TestSqlServer sqlServer) : ApiFixture<Program>(sqlServer)
{
    public const string Acme = "acme-events";

    public const string Globex = "globex-live";

    public const string WebhookSecret = "flow-tests-webhook-secret";

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    protected override string ConnectionStringName => PaymentsNames.ConnectionStringName;

    /// <summary>The PSP behind the adapter.</summary>
    public FakePspServer Psp { get; } = new();

    /// <summary>Delivers every module's outbox once (relay off in tests).</summary>
    public Task<int> RelayAsync(CancellationToken cancellationToken) =>
        Factory.Services.GetRequiredService<OutboxRelay>().RelayOnceAsync(cancellationToken);

    /// <summary>
    /// Runs the asynchronous part until <paramref name="isDone"/> holds: relay and due jobs, round after round (in-process, deterministic);
    /// fails when nothing moves any more and it still does not hold.
    /// </summary>
    public virtual async Task SettleAsync(Func<Task<bool>> isDone, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(isDone);
        for (var round = 0; round < 30; round++)
        {
            var relayed = await RelayAsync(cancellationToken);
            await Factory.Services.GetRequiredService<InMemoryJobs>().RunDueAsync(cancellationToken);
            if (await isDone()) return;
            if (relayed == 0 && round > 0) break;
        }

        Assert.Fail("The flow settled without reaching the expected state.");
    }

    /// <summary>Lets <paramref name="duration"/> pass on the fake clock, running the jobs that fall due on the way.</summary>
    public virtual Task PassAsync(TimeSpan duration, CancellationToken cancellationToken) =>
        Factory.Services.GetRequiredService<InMemoryJobs>().AdvanceAsync(duration, Time.Advance, cancellationToken);

    /// <summary>How long a transport-backed fixture waits for a flow to settle.</summary>
    protected static TimeSpan SettleTimeout => Patience;

    /// <summary>Every database of the host, as the deploy step's `migrate` does (with <see cref="MigrationSettings"/>).</summary>
    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken) =>
        DatabaseMigrations.RunAsync(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>(MigrationSettings(connectionString))
            {
                [$"ConnectionStrings:{HostSettings.DefaultConnectionStringName}"] = connectionString,
            })
            .Build(), cancellationToken);

    /// <summary>Extra settings the `migrate` step sees for the database (Hangfire: <c>Host:JobsAdapter</c> and its connection string).</summary>
    protected virtual IReadOnlyDictionary<string, string?> MigrationSettings(string connectionString) => new Dictionary<string, string?>();

    protected override void ConfigureFactory(ModeratoWebApplicationFactory<Program> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        factory
            .WithSetting("environment", "Testing")
            .WithConnectionString(HostSettings.DefaultConnectionStringName, Database.ConnectionString)
            .WithConnectionString(HostSettings.AuditConnectionStringName, Database.ConnectionString)
            .WithSetting("Moderato:Messaging:Relay:IsEnabled", "false")
            .WithSetting(HostSettings.IsJobsWorkerEnabled, "false")
            .WithSetting($"{FakePspOptions.Section}:WebhookSecret", WebhookSecret)
            .WithSetting($"Moderato:Http:Clients:{FakePspClient.ClientName}:AttemptTimeout", "00:00:00.200")
            .ConfigureServices(services => services.AddHttpClient(FakePspClient.ClientName).ConfigurePrimaryHttpMessageHandler(() => Psp));
        ConfigureTransport(factory);
    }

    /// <summary>The transport and jobs adapter (default: in-process and in-memory, the host's defaults).</summary>
    protected virtual void ConfigureTransport(ModeratoWebApplicationFactory<Program> factory)
    {
    }

    public HttpClient Client(string tenant, string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).InTenant(tenant).WithPermissions(permissions));

    /// <summary>A buyer: holds seats and pays for their own orders.</summary>
    public HttpClient Customer(string userId, string tenant = Acme) => Client(tenant, userId, ReservationsPermissions.OrdersPlace);

    /// <summary>Catalog's programmer: halls and performances.</summary>
    public HttpClient Programmer(string tenant = Acme) => Client(tenant, $"programmer@{tenant}", [.. CatalogPermissions.All]);

    /// <summary>The back office: orders, discount codes and payments.</summary>
    public HttpClient BackOffice(string tenant = Acme) =>
        Client(tenant, $"office@{tenant}", [ReservationsPermissions.OrdersManage, ReservationsPermissions.DiscountsManage, ReservationsPermissions.Read, .. PaymentsPermissions.All]);
}
