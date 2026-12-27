using Microsoft.Extensions.Logging;
using Moderato.Migrations;

namespace Moderato.Modules.Files.Migrations;

/// <summary>Runs the files module's migrations, with its own history <c>files.VersionInfo</c>.</summary>
public static class FilesMigrations
{
    /// <summary>The module's schema.</summary>
    public const string Schema = "files";

    /// <summary>Applies the pending migrations.</summary>
    /// <param name="connectionString">The files database, with rights to run DDL.</param>
    /// <param name="loggerFactory">Logs every applied migration; none: silent.</param>
    public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) =>
        ModuleMigrations.MigrateUp(
            connectionString,
            Schema,
            FrameworkTables.Outbox,
            typeof(FilesMigrations).Assembly,
            loggerFactory);
}
