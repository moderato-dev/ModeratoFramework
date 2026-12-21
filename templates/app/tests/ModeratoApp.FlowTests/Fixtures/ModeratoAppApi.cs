using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging;
using Moderato.Migrations;
using Moderato.Testing.Integration;
using ModeratoApp.Host;
using ModeratoApp.Migrator;

namespace ModeratoApp.FlowTests.Fixtures;

/// <summary>
/// The whole host (every module) on its own migrated database, environment <c>Testing</c>, relay and job worker off: a
/// flow calls <c>RelayAsync</c> and <c>Jobs.AdvanceAsync</c> itself. Stub every outbound integration here (an
/// un-stubbed call to a non-loopback host fails at once): <c>factory.ReplaceService&lt;IPort&gt;(...)</c> or
/// <c>AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(...)</c>.
/// </summary>
public sealed class ModeratoAppApi(
    TestSqlServer sqlServer
) : ApiFixture<Program>(sqlServer)
{
    /// <summary>
    /// The tenant the flows act in: the first of <c>Moderato:MultiTenancy:Tenants</c> (the <c>tenants</c> template
    /// parameter). Never a constant in a test.
    /// </summary>
    public string Tenant => ConfiguredTenants.First(Services.GetRequiredService<IConfiguration>());

    /// <summary>
    /// Another tenant (the second one configured), for the tests that prove tenant isolation (a 404 across tenants).
    /// </summary>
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

    /// <summary>
    /// A client of <paramref name="tenant"/> with <paramref name="permissions"/>, as user <paramref name="userId"/>.
    /// </summary>
    public HttpClient Client(string tenant, string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).InTenant(tenant).WithPermissions(permissions));
}
