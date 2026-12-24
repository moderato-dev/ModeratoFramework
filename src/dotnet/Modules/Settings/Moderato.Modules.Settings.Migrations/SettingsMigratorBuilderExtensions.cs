using Moderato.Modules.Settings.Migrations;
using Moderato.Settings.Abstractions;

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

    /// <summary>Data migration after a limit got tighter in code: corrects the stored values that do not fit
    /// <paramref name="limit"/>, once per <paramref name="name"/>. Add it after <see cref="AddSettings"/>.</summary>
    public static MigratorBuilder CorrectSettings(
        this MigratorBuilder migrator,
        string name,
        string key,
        SettingLimit limit,
        SettingCorrection correction,
        string connectionStringName = ConnectionStringName)
    {
        ArgumentNullException.ThrowIfNull(migrator);
        return migrator.Add(connectionStringName, (connectionString, _) =>
            SettingsMigrations.CorrectValues(connectionString, name, key, limit, correction));
    }
}
