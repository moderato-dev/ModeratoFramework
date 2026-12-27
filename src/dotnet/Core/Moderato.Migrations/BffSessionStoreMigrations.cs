using Microsoft.Extensions.Logging;
using Moderato.Migrations.Bff.Migrations;

namespace Moderato.Migrations;

/// <summary>
/// Creates the session table <c>bff.Sessions</c>, with its own history <c>bff.VersionInfo</c>: one line in the app's
/// Migrator (<c>BffSessionStoreMigrations.MigrateUp(connectionString)</c>).
/// </summary>
public static class BffSessionStoreMigrations
{
    /// <summary>
    /// The schema (<c>BffSqlServerExtensions.Schema</c> of <c>Moderato.AspNetCore.Bff.SqlServer</c>).
    /// </summary>
    public const string Schema = "bff";

    /// <summary>Applies the pending session store migrations.</summary>
    /// <param name="connectionString">The database that holds the sessions, with rights to run DDL.</param>
    /// <param name="loggerFactory">Logs every applied migration (the Migrator's console); none: silent.</param>
    public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) =>
        // Scoped to the Bff namespace: a [Migration] added elsewhere in this assembly must never run under the bff
        // schema.
        ModuleMigrations.MigrateUp(
            connectionString,
            Schema,
            FrameworkTables.None,
            typeof(M_20261217_0001_CreateBffSessions).Assembly,
            typeof(M_20261217_0001_CreateBffSessions).Namespace,
            loggerFactory,
            tags: null);
}
