namespace Banking.Host;

/// <summary>
/// The names the host shares with the tests: the connection strings and the cultures. Its settings:
/// <see cref="WebHostOptions"/>.
/// </summary>
public static class HostSettings
{
    /// <summary>The audit module's database.</summary>
    public const string AuditConnectionStringName = "Audit";

    /// <summary>Hangfire's database.</summary>
    public const string JobsConnectionStringName = "Jobs";

    /// <summary>The cultures of the app: English (default) and Dutch.</summary>
    public static readonly string[] Cultures = ["en", "nl"];
}
