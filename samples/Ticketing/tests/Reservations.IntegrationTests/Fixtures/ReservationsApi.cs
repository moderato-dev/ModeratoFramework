using Catalog.Application.Contracts;
using Reservations.Application.Contracts;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared;
using Reservations.Infrastructure.Database.Seatings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Jobs.InMemory;
using Moderato.Messaging;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Testing.Integration;
using Ticketing.Host;
using Ticketing.Host.Migrations;

namespace Reservations.IntegrationTests.Fixtures;

/// <summary>
/// The host on its own migrated database (one per test class), in environment <c>Testing</c> (the production rules: no
/// exception details, idempotency stores required), with the relay and the job worker off (tests run them), Catalog in the
/// same host (it puts performances on sale and answers price lists), and deterministic concurrent holds.
/// </summary>
public sealed class ReservationsApi(TestSqlServer sqlServer) : ApiFixture<Program>(sqlServer)
{
    /// <summary>The tenant the tests act in (the host's configuration lists it).</summary>
    public const string Acme = "acme-events";

    /// <summary>The other tenant: its data must not exist for <see cref="Acme"/> (404).</summary>
    public const string Globex = "globex-live";

    protected override string ConnectionStringName => ReservationsNames.ConnectionStringName;

    /// <summary>The in-memory jobs (worker off): <c>Jobs.AdvanceAsync(span, Time.Advance, ct)</c> runs what falls due.</summary>
    public InMemoryJobs Jobs => Factory.Services.GetRequiredService<InMemoryJobs>();

    /// <summary>Lets another buyer hold a seat between a use case's load and save of a seating (409 scenario).</summary>
    public ConcurrentHolds ConcurrentHolds => Factory.Services.GetRequiredService<ConcurrentHolds>();

    /// <summary>Delivers every module's outbox to its subscribers, once (the relay is off in tests).</summary>
    public Task RelayAsync(CancellationToken cancellationToken) =>
        Factory.Services.GetRequiredService<OutboxRelay>().RelayOnceAsync(cancellationToken);

    /// <summary>A scope of <paramref name="tenant"/>, as a subscriber or another module's handler would run.</summary>
    public AsyncServiceScope TenantScope(string tenant = Acme)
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
            services.AddSingleton<ConcurrentHolds>();
            services.AddScoped<SeatingRepository>();
            services.AddScoped<ISeatingRepository, InterleavingSeatingRepository>();
            // Payments (same host) opens a PSP session on every checkout: the in-memory PSP, not psp.example.com.
            services.AddHttpClient("fake-psp").ConfigurePrimaryHttpMessageHandler(() => Psp);
        });

    /// <summary>The PSP Payments talks to when an order is checked out (kept for the fixture's lifetime).</summary>
    public global::Payments.IntegrationTests.Fixtures.FakePspServer Psp { get; } = new();

    /// <summary>A client of <paramref name="tenant"/> with <paramref name="permissions"/>, as user <paramref name="userId"/>.</summary>
    public HttpClient Client(string tenant, string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).InTenant(tenant).WithPermissions(permissions));

    /// <summary>A customer of <paramref name="tenant"/>: holds seats and handles their own orders.</summary>
    public HttpClient Customer(string userId = "customer-1", string tenant = Acme) => Client(tenant, userId, ReservationsPermissions.OrdersPlace);

    /// <summary>The back office of <paramref name="tenant"/>: every order.</summary>
    public HttpClient BackOffice(string tenant = Acme) => Client(tenant, $"office@{tenant}", ReservationsPermissions.OrdersManage);

    /// <summary>A reader of <paramref name="tenant"/>.</summary>
    public HttpClient Reader(string tenant = Acme) => Client(tenant, $"reader@{tenant}", ReservationsPermissions.Read);

    /// <summary>Who manages the discount codes of <paramref name="tenant"/>.</summary>
    public HttpClient Marketing(string tenant = Acme) => Client(tenant, $"marketing@{tenant}", ReservationsPermissions.DiscountsManage);

    /// <summary>Catalog's manager of <paramref name="tenant"/>: halls and performances.</summary>
    public HttpClient Programmer(string tenant = Acme) => Client(tenant, $"programmer@{tenant}", [.. CatalogPermissions.All]);
}
