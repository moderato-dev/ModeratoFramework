using Microsoft.Extensions.Logging;
using Moderato.Migrations;

namespace Moderato.Modules.Settings.Migrations;

/// <summary>Runs the settings module's migrations, with its own history <c>settings.VersionInfo</c>: one line in the
/// app's Migrator (<c>migrator.AddSettings()</c>).</summary>
public static class SettingsMigrations
{
    /// <summary>The module's schema (<c>SettingsTables.Schema</c> of <c>Moderato.Modules.Settings</c>).</summary>
    public const string Schema = "settings";

    /// <summary>Applies the settings module's pending migrations.</summary>
    /// <param name="connectionString">The settings database, with rights to run DDL.</param>
    /// <param name="loggerFactory">Logs the module and every applied migration; none: silent.</param>
    public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) =>
        ModuleMigrations.MigrateUp(connectionString, Schema, typeof(SettingsMigrations).Assembly, loggerFactory);
}
