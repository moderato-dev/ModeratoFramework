using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging;
using Moderato.Migrations;
using Moderato.Testing.Integration;
using ModeratoApp.Host;
using ModeratoApp.Migrator;

namespace ModeratoApp.FlowTests.Fixtures;

public sealed class ModeratoAppApi(
    TestSqlServer sqlServer
) : ApiFixture<Program>(sqlServer)
{
    public string Tenant => ConfiguredTenants.First(Services.GetRequiredService<IConfiguration>());
    public string OtherTenant => ConfiguredTenants.Second(Services.GetRequiredService<IConfiguration>());

    protected override string ConnectionStringName => HostSettings.DefaultConnectionStringName;

    protected override IReadOnlyCollection<string> OtherConnectionStringNames =>
        [HostSettings.AuditConnectionStringName];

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

    public HttpClient Client(string tenant, string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).InTenant(tenant).WithPermissions(permissions));
}
