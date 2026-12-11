using Moderato.Testing.Integration;
using ModeratoApp.Host;
using ModeratoApp.Host.Migrations;
using ModeratoModule.Domain.Shared;

namespace ModeratoModule.IntegrationTests.Fixtures;

/// <summary>
/// The host on its own migrated database (one per test class), in environment <c>Testing</c> (the production rules: no
/// exception details, idempotency stores required), with the relay and the job worker off (tests run them).
/// </summary>
public sealed class ModeratoModuleApi(TestSqlServer sqlServer) : ApiFixture<Program>(sqlServer)
{
    /// <summary>The tenant the tests act in (the host's configuration lists it).</summary>
    public const string Acme = "acme";

    protected override string ConnectionStringName => ModeratoModuleNames.ConnectionStringName;

    /// <summary>The default (what modules without their own connection string use) and the audit module's database are the test database too.</summary>
    protected override IReadOnlyCollection<string> OtherConnectionStringNames => [HostSettings.DefaultConnectionStringName, HostSettings.AuditConnectionStringName];

    /// <summary>
    /// The host's own migrate command: every module the host installs (the host boots them all, so their jobs and subscribers
    /// need their tables), the audit module, and Hangfire's schema when a test sets <c>Host:JobsAdapter</c>.
    /// </summary>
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
