namespace Banking.Host;

public static class HostSettings
{
    public const string AuditConnectionStringName = "Audit";
    public const string JobsConnectionStringName = "Jobs";
    public static readonly string[] Cultures = ["en", "nl"];
}
