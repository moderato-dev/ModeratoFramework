using Banking.Application.Contracts;
using Banking.Domain.Accounts;
using Banking.Domain.Shared;
using Banking.Host;
using Banking.Infrastructure.Database.Accounts;
using Banking.Infrastructure.Sanctions;
using Banking.Migrator;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;

namespace Banking.IntegrationTests.Fixtures;

/// <summary>
/// The Banking host on its own migrated database (one per test class), in environment <c>Testing</c> (the production rules:
/// no exception details, idempotency stores required), with a fake sanctions service behind the real HTTP adapter, the relay
/// and the job worker off (tests run them), and a hook that saves a concurrent change between a use case's load and save.
/// </summary>
public sealed class BankingApi(TestSqlServer sqlServer) : ApiFixture<Program>(sqlServer)
{
    public const string Acme = "acme";

    public const string Globex = "globex";

    public FakeSanctionsService Sanctions { get; } = new();

    public ConcurrentWrites ConcurrentWrites { get; } = new();

    protected override string ConnectionStringName => BankingNames.ConnectionStringName;

    protected override IReadOnlyCollection<string> OtherConnectionStringNames => [HostSettings.AuditConnectionStringName];

    /// <summary>The Migrator's own code, against the test database: every module, and the deploy step is tested too.</summary>
    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken) =>
        DatabaseMigrations.RunAsync(MigrationConfiguration(connectionString), cancellationToken);

    // <snippet:banking-api-configure-factory>
    // settings for tests, relay and jobs worker off (the tests run them), fakes for outbound ports.
    protected override void ConfigureFactory(ModeratoWebApplicationFactory<Program> factory) => factory
        .WithSetting("environment", "Testing")
        .WithSetting("Moderato:Messaging:Relay:IsEnabled", "false")
        .WithSetting(HostSettings.IsJobsWorkerEnabled, "false")
        .ConfigureServices(services =>
        {
            services.AddHttpClient(SanctionsScreeningClient.ClientName).ConfigurePrimaryHttpMessageHandler(() => Sanctions);
            services.AddSingleton(ConcurrentWrites);
            services.RemoveAll<IAccountRepository>();
            services.AddScoped<AccountRepository>();
            services.AddScoped<IAccountRepository>(provider => new InterleavingAccountRepository(
                provider.GetRequiredService<AccountRepository>(), provider.GetRequiredService<IServiceScopeFactory>(),
                provider.GetRequiredService<ITenantContext>(), ConcurrentWrites));
        });
    // </snippet:banking-api-configure-factory>

    /// <summary>A client of <paramref name="tenant"/> with <paramref name="permissions"/>, as user <paramref name="userId"/>.</summary>
    public HttpClient Client(string tenant, string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).InTenant(tenant).WithPermissions(permissions));

    /// <summary>A bank employee of <paramref name="tenant"/> with every Banking permission except reading only their own accounts.</summary>
    public HttpClient Teller(string tenant = Acme) =>
        Client(tenant, "teller-1", [.. BankingPermissions.All.Where(p => p != BankingPermissions.AccountsReadOwn)]);

    /// <summary>Runs <paramref name="work"/> in a scope of <paramref name="tenant"/>, as a request of that tenant would.</summary>
    public async Task<T> InTenantAsync<T>(string tenant, Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.From(tenant));
        return await work(scope.ServiceProvider);
    }
}
