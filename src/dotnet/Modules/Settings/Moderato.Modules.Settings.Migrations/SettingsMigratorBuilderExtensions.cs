using Moderato.Modules.Settings.Migrations;

namespace Moderato.Migrations;

/// <summary>Adds the settings module to the app's Migrator.</summary>
public static class SettingsMigratorBuilderExtensions
{
    /// <summary>The connection string of the settings database; without it the Migrator uses its default.</summary>
    public const string ConnectionStringName = "Settings";

    /// <summary>Migrates the settings module.</summary>
    public static MigratorBuilder AddSettings(
        this MigratorBuilder migrator,
        string connectionStringName = ConnectionStringName)
    {
        ArgumentNullException.ThrowIfNull(migrator);
        return migrator.Add(connectionStringName, SettingsMigrations.MigrateUp);
    }
}
