namespace Banking.Host;

public static class HostSettings
{
    public const string AuditConnectionStringName = "Audit";
    public const string DefaultConnectionStringName = "Default";
    public const string JobsConnectionStringName = "Jobs";
    public const string McpEndpoint = "/mcp";
    public static readonly string[] Cultures = ["en", "nl"];
}
