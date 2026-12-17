using Moderato.Testing.Integration;
using ModeratoApp.Composition;
using ModeratoApp.Migrator;

namespace ModeratoApp.FlowTests.Fixtures;

/// <summary>
/// The whole host (every module) on its own migrated database, environment <c>Testing</c>, relay and job worker off: a flow
/// calls <c>RelayAsync</c> and <c>Jobs.AdvanceAsync</c> itself. Stub every outbound integration here (an un-stubbed call to a
/// non-loopback host fails at once): <c>factory.ReplaceService&lt;IPort&gt;(...)</c> or <c>AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(...)</c>.
/// </summary>
public sealed class ModeratoAppApi(TestSqlServer sqlServer) : ApiFixture<Program>(sqlServer)
{
    /// <summary>A tenant of <c>Moderato:MultiTenancy:Tenants</c>.</summary>
    public const string Acme = "acme";

    protected override string ConnectionStringName => HostSettings.DefaultConnectionStringName;

    protected override IReadOnlyCollection<string> OtherConnectionStringNames => [HostSettings.AuditConnectionStringName];

    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken) =>
        DatabaseMigrations.RunAsync(MigrationConfiguration(connectionString), cancellationToken);

    protected override void ConfigureFactory(ModeratoWebApplicationFactory<Program> factory) => factory
        .WithSetting("environment", "Testing")
        .WithSetting("Moderato:Messaging:Relay:IsEnabled", "false")
        .WithSetting(HostSettings.IsJobsWorkerEnabled, "false");

    /// <summary>A client of <paramref name="tenant"/> with <paramref name="permissions"/>, as user <paramref name="userId"/>.</summary>
    public HttpClient Client(string tenant, string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).InTenant(tenant).WithPermissions(permissions));
}
