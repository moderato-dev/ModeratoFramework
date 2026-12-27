using Microsoft.Extensions.Logging;
using Moderato.Migrations;

namespace Moderato.Modules.Audit.Migrations;

/// <summary>
/// Runs the audit module's migrations, with its own history <c>audit.VersionInfo</c>: one line in the app's Migrator,
/// next to the app's modules (<c>AuditMigrations.MigrateUp(connectionString)</c>).
/// </summary>
public static class AuditMigrations
{
    /// <summary>The module's schema (<c>AuditTables.Schema</c> of <c>Moderato.Modules.Audit</c>).</summary>
    public const string Schema = "audit";

    /// <summary>Applies the audit module's pending migrations.</summary>
    /// <param name="connectionString">The audit database, with rights to run DDL.</param>
    /// <param name="loggerFactory">Logs the module and every applied migration (the Migrator's console); none:
    /// silent.</param>
    public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) =>
        ModuleMigrations.MigrateUp(
            connectionString,
            Schema,
            FrameworkTables.Outbox,
            typeof(AuditMigrations).Assembly,
            loggerFactory);
}
