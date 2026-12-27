using Microsoft.Extensions.Logging;
using Moderato.Migrations;

namespace Moderato.Modules.Platform.Migrations;

/// <summary>Runs the platform module's migrations, with its own history <c>platform.VersionInfo</c>.</summary>
public static class PlatformMigrations
{
    /// <summary>The module's schema (<c>PlatformModule.ModuleName</c>).</summary>
    public const string Schema = "platform";

    /// <summary>Applies the platform module's pending migrations.</summary>
    /// <param name="connectionString">The database, with rights to run DDL.</param>
    /// <param name="loggerFactory">Logs the module and every applied migration; none: silent.</param>
    public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) =>
        ModuleMigrations.MigrateUp(
            connectionString,
            Schema,
            FrameworkTables.Outbox,
            typeof(PlatformMigrations).Assembly,
            loggerFactory);
}
