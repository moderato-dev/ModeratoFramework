//#if (hasIntegration)
using Microsoft.Extensions.Configuration;
using Moderato.Http;
//#endif
using Moderato.Testing.Integration;
using ModeratoModule.Database.Migrations;
using ModeratoModule.Domain.Shared;
//#if (hasIntegration)
using ModeratoModule.Infrastructure.ModeratoIntegration;
//#endif
using ModeratoModule.Module;

namespace ModeratoModule.IntegrationTests.Fixtures;

public sealed class ModeratoModuleApi(
    TestSqlServer sqlServer
) : ModuleFixture<ModeratoModuleModule>(sqlServer)
{
//#if (!singleTenant)
    public const string Tenant = "0193f000-0000-7000-8000-000000000001";

//#endif
    protected override string ConnectionStringName => ModeratoModuleNames.ConnectionStringName;

    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        ModeratoModuleMigrations.MigrateUp(connectionString);
        return Task.CompletedTask;
    }

    protected override void ConfigureHost(ModuleHostBuilder builder) => builder
//#if (hasIntegration)
        // The outbound client needs an address (the test host refuses real calls: stub the handler per test).
        .WithSetting(
            ConfigurationPath.Combine(
                ModeratoHttpClientOptions.SectionName,
                ModeratoIntegrationClient.ClientName,
                nameof(ModeratoHttpClientOptions.BaseAddress)),
            "https://integration.example.com/v1/")
//#endif
//#if (singleTenant)
        .WithoutMultiTenancy();

    public HttpClient UserClient(string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).WithPermissions(permissions));
//#else
        .WithTenants(Tenant);

    public HttpClient UserClient(string userId, params string[] permissions) => Client(Tenant, userId, permissions);

    public HttpClient Client(string tenant, string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).InTenant(tenant).WithPermissions(permissions));
//#endif
}
