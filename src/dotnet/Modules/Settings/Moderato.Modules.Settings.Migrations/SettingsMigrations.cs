using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Moderato.Migrations;
using Moderato.Settings.Abstractions;

namespace Moderato.Modules.Settings.Migrations;

/// <summary>Runs the settings module's migrations, with its own history <c>settings.VersionInfo</c>: one line in the
/// app's Migrator (<c>migrator.AddSettings()</c>).</summary>
public static class SettingsMigrations
{
    /// <summary>The module's schema (<c>SettingsTables.Schema</c> of <c>Moderato.Modules.Settings</c>).</summary>
    public const string Schema = "settings";

    /// <summary>The longest name of a correction.</summary>
    public const int NameMaxLength = 128;

    /// <summary>Applies the settings module's pending migrations.</summary>
    /// <param name="connectionString">The settings database, with rights to run DDL.</param>
    /// <param name="loggerFactory">Logs the module and every applied migration; none: silent.</param>
    public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) =>
        ModuleMigrations.MigrateUp(
            connectionString,
            Schema,
            FrameworkTables.Outbox,
            typeof(SettingsMigrations).Assembly,
            loggerFactory);

    /// <summary>Asks the settings module to correct the stored values that do not fit <paramref name="limit"/>, once
    /// per <paramref name="name"/>. The app's hosts do it, audited, within five minutes; until then the values in use
    /// are within the limit already.</summary>
    /// <returns>Whether it was new.</returns>
    public static bool CorrectValues(
        string connectionString,
        string name,
        string key,
        SettingLimit limit,
        SettingCorrection correction)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, NameMaxLength, nameof(name));
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(limit);
        if (correction == SettingCorrection.Nearest && limit.Choices is not null)
            throw new ArgumentException("Choices have no nearest value: use Reset.", nameof(correction));

        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO [settings].[SettingCorrections] ([Id], [Key], [Correction], [Limit], [RequestedAt])
            SELECT @Id, @Key, @Correction, @Limit, SYSDATETIMEOFFSET()
            WHERE NOT EXISTS (
                SELECT 1 FROM [settings].[SettingCorrections] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = @Id);
            """;
        command.Parameters.AddWithValue("@Id", name);
        command.Parameters.AddWithValue("@Key", key);
        command.Parameters.AddWithValue("@Correction", correction.ToString());
        command.Parameters.AddWithValue("@Limit", limit.ToJson());
        return command.ExecuteNonQuery() == 1;
    }
}
