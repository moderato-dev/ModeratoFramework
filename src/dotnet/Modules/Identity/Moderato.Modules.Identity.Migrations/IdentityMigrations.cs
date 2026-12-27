using Microsoft.Extensions.Logging;
using Moderato.Migrations;

namespace Moderato.Modules.Identity.Migrations;

/// <summary>
/// Runs the identity module's migrations, with its own history <c>identity.VersionInfo</c>: one line in the app's
/// Migrator, next to the app's modules (<c>migrator.AddIdentity(hasUsersPerTenant: true)</c>).
/// </summary>
public static class IdentityMigrations
{
    /// <summary>The module's schema (<c>IdentityModuleTables.Schema</c> of <c>Moderato.Modules.Identity</c>).</summary>
    public const string Schema = "identity";

    internal const string UsersPerTenantTag = "users-per-tenant";

    /// <summary>Applies the identity module's pending migrations.</summary>
    /// <param name="connectionString">The identity database, with rights to run DDL.</param>
    /// <param name="hasUsersPerTenant">The host's choice (<c>UseUsersPerTenant()</c>): adds the tenant columns.</param>
    /// <param name="loggerFactory">Logs the module and every applied migration (the Migrator's console); none:
    /// silent.</param>
    public static void MigrateUp(
        string connectionString,
        bool hasUsersPerTenant,
        ILoggerFactory? loggerFactory = null) =>
        ModuleMigrations.MigrateUp(
            connectionString,
            Schema,
            FrameworkTables.Outbox,
            typeof(IdentityMigrations).Assembly,
            loggerFactory,
            hasUsersPerTenant ? [UsersPerTenantTag] : []);
}
