namespace Moderato.Modules.Settings.Infrastructure.Database;

/// <summary>The settings module's tables in schema <c>settings</c>, as its DbContext maps them. The app's Migrator
/// creates them (<c>Moderato.Modules.Settings.Migrations</c>).</summary>
public static class SettingsTables
{
    /// <summary>The module's schema.</summary>
    public const string Schema = "settings";

    /// <summary>The stored values, one row per setting, layer and scope.</summary>
    public const string ValuesTableName = "SettingValues";

    /// <summary>The limits and locks, one row per setting, layer and scope.</summary>
    public const string LimitsTableName = "SettingLimits";

    /// <summary>The corrections of values that no longer fit a limit, waiting or done.</summary>
    public const string CorrectionsTableName = "SettingCorrections";

    /// <summary>The encrypted secrets of <c>UseDatabaseSecretStore()</c>.</summary>
    public const string SecretsTableName = "SettingSecrets";

    internal const string SecretNameCollation = "Latin1_General_100_BIN2";

    /// <summary>One row that every change increases: how an instance sees that another one changed a value.</summary>
    public const string RevisionTableName = "SettingsRevision";
}
