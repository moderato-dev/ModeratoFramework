using Banking.Application.Contracts;
using Banking.Database.Migrations;
using Banking.Domain.Accounts;
using Banking.Domain.Shared;
using Banking.Infrastructure.Database.Accounts;
using Banking.Infrastructure.Sanctions;
using Banking.Module;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.Http;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Testing.Integration;

namespace Banking.IntegrationTests.Fixtures;

/// <summary>
/// The Banking module alone (no app host) on its own migrated database (one per test class), in environment
/// <c>Testing</c> (the production rules: no exception details, idempotency stores required), with a fake sanctions
/// service behind the real HTTP adapter, the relay and the job worker off (tests run them), and a hook that saves a
/// concurrent change between a use case's load and save.
/// </summary>
public sealed class BankingApi(
    TestSqlServer sqlServer
) : ModuleFixture<BankingModule>(sqlServer)
{
    public const string Acme = "acme";

    public const string Globex = "globex";

    public FakeSanctionsService Sanctions { get; } = new();

    public ConcurrentWrites ConcurrentWrites { get; } = new();

    protected override string ConnectionStringName => BankingNames.ConnectionStringName;

    /// <summary>The module's own migrations, against the test database.</summary>
    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        BankingMigrations.MigrateUp(connectionString);
        return Task.CompletedTask;
    }

    // <snippet:banking-api-configure-factory>
    // tenants, fakes for outbound ports; the host already has the relay and the jobs worker off (the tests run them).
    protected override void ConfigureHost(ModuleHostBuilder builder) => builder
        .WithTenants(Acme, Globex)
        .WithCultures("en", "nl")
        .WithSetting(
            ConfigurationPath.Combine(
                ModeratoHttpClientOptions.SectionName,
                SanctionsScreeningClient.ClientName,
                nameof(ModeratoHttpClientOptions.BaseAddress)),
            "https://sanctions.example.com/v1/")
        .ConfigureServices(services =>
        {
            services.AddHttpClient(SanctionsScreeningClient.ClientName).ConfigurePrimaryHttpMessageHandler(
                () => Sanctions);
            services.AddSingleton(ConcurrentWrites);
            services.RemoveAll<IAccountRepository>();
            services.AddScoped<AccountRepository>();
            services.AddScoped<IAccountRepository>(provider => new InterleavingAccountRepository(
                provider.GetRequiredService<AccountRepository>(), provider.GetRequiredService<IServiceScopeFactory>(),
                provider.GetRequiredService<ITenantContext>(), ConcurrentWrites));
        });
    // </snippet:banking-api-configure-factory>

    /// <summary>
    /// A client of <paramref name="tenant"/> with <paramref name="permissions"/>, as user <paramref name="userId"/>.
    /// </summary>
    public HttpClient Client(string tenant, string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).InTenant(tenant).WithPermissions(permissions));

    /// <summary>
    /// A bank employee of <paramref name="tenant"/> with every Banking permission except reading only their own
    /// accounts.
    /// </summary>
    public HttpClient Teller(string tenant = Acme) =>
        Client(tenant, "teller-1", [.. BankingPermissions.All.Where(p => p != BankingPermissions.AccountsReadOwn)]);

    /// <summary>
    /// Runs <paramref name="work"/> in a scope of <paramref name="tenant"/>, as a request of that tenant would.
    /// </summary>
    public Task<T> InTenantAsync<T>(string tenant, Func<IServiceProvider, Task<T>> work) =>
        Host.InTenantAsync(tenant, work);
}
