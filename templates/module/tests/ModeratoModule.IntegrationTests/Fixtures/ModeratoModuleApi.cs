using Moderato.Testing.Integration;
using ModeratoApp.Host;
using ModeratoApp.Host.Migrations;
using ModeratoModule.Domain.Shared;
using ModeratoModule.Infrastructure.Database.Migrations;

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

    /// <summary>The module's migrations and the audit module's: the other modules of the host are not this fixture's business.</summary>
    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        ModeratoModuleMigrations.MigrateUp(connectionString);
        DatabaseMigrations.MigrateAudit(connectionString);
        return Task.CompletedTask;
    }

    protected override void ConfigureFactory(ModeratoWebApplicationFactory<Program> factory) => factory
        .WithSetting("environment", "Testing")
        .WithConnectionString(HostSettings.DefaultConnectionStringName, Database.ConnectionString)
        .WithConnectionString(HostSettings.AuditConnectionStringName, Database.ConnectionString)
        .WithSetting("Moderato:Messaging:Relay:IsEnabled", "false")
        .WithSetting(HostSettings.IsJobsWorkerEnabled, "false");

    /// <summary>A client of <paramref name="tenant"/> with <paramref name="permissions"/>, as user <paramref name="userId"/>.</summary>
    public HttpClient Client(string tenant, string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).InTenant(tenant).WithPermissions(permissions));
}
