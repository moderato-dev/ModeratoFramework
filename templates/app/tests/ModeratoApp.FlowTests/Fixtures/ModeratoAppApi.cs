using Microsoft.Extensions.Configuration;
//#if (!singleTenant && !tenantDb)
using Microsoft.Extensions.DependencyInjection;
//#endif
using Moderato.Messaging;
using Moderato.Migrations;
//#if (tenantDb)
using Moderato.Modules.Tenants.Contracts;
//#endif
using Moderato.Testing.Integration;
using ModeratoApp.Host;
//#if (tenantDb)
using ModeratoApp.Host.Seeding;
//#endif
using ModeratoApp.Migrator;

namespace ModeratoApp.FlowTests.Fixtures;

public sealed class ModeratoAppApi(
    TestSqlServer sqlServer
) : ApiFixture<Program>(sqlServer)
{
//#if (tenantDb)
    private readonly IReadOnlyList<NewTenant> _tenants = DemoData.Tenants;

    public string Tenant => $"{_tenants[0].Id}";
    public string OtherTenant => $"{_tenants[1].Id}";

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await DemoData.CreateTenantsAsync(Services, CancellationToken.None);
    }

//#elseif (!singleTenant)
    public string Tenant => ConfiguredTenants.First(Services.GetRequiredService<IConfiguration>());
    public string OtherTenant => ConfiguredTenants.Second(Services.GetRequiredService<IConfiguration>());

//#endif
    protected override string ConnectionStringName => HostSettings.DefaultConnectionStringName;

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
            "false");

//#if (singleTenant)
    public HttpClient Client(string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).WithPermissions(permissions));
//#else
    public HttpClient Client(string tenant, string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).InTenant(tenant).WithPermissions(permissions));
//#endif
}
