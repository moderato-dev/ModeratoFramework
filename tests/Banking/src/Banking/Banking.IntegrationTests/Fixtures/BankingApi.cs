using Banking.Application.Contracts;
using Banking.Application.Contracts.Branches;
using Banking.Database.Migrations;
using Banking.Domain.Accounts;
using Banking.Domain.Shared;
using Banking.Infrastructure.Database.Accounts;
using Banking.Infrastructure.Sanctions;
using Banking.Module;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.AspNetCore.Units;
using Moderato.Http;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Testing.Integration;
using Moderato.Testing.Integration.Mcp;

namespace Banking.IntegrationTests.Fixtures;

public sealed class BankingApi(
    TestSqlServer sqlServer
) : ModuleFixture<BankingModule>(sqlServer)
{
    public const string Acme = "0193f000-0000-7000-8000-000000000001";

    public const string Globex = "0193f000-0000-7000-8000-000000000002";

    public FakeSanctionsService Sanctions { get; } = new();

    public ConcurrentWrites ConcurrentWrites { get; } = new();

    protected override string ConnectionStringName => BankingNames.ConnectionStringName;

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
        .WithMcp() // the tools on /mcp, as the host maps them; only in an app with MCP
        .WithSetting(
            ConfigurationPath.Combine(
                ModeratoHttpClientOptions.SectionName,
                SanctionsScreeningClient.ClientName,
                nameof(ModeratoHttpClientOptions.BaseAddress)),
            "https://sanctions.example.com/v1/")
        .ConfigureServices(services =>
        {
            services.AddModeratoUnitResolution(units => units // as the host; only in an app with units
                .UsePath<Branch>("/r/{region}/b/{branch}")
                .ListWith<Region>(BankingPermissions.BoxesRead)
                .ListWith<Branch>(BankingPermissions.BoxesRead));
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

    public HttpClient Client(string tenant, string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).InTenant(tenant).WithPermissions(permissions));

    public HttpClient Teller(string tenant = Acme) =>
        Client(tenant, "teller-1", [.. BankingPermissions.All.Where(p => p != BankingPermissions.AccountsReadOwn)]);

    public Task<T> InTenantAsync<T>(string tenant, Func<IServiceProvider, Task<T>> work) =>
        Host.InTenantAsync(tenant, work);
}
