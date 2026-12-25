using System.Text.Json;
using Payments.Infrastructure.FakePsp;

namespace Ticketing.Host;

public static class HostSettings
{
    public const string ConnectionStringsSection = "ConnectionStrings";
    public const string AuditConnectionStringName = "Audit";
    public const string AuthorizationServerConnectionStringName = "AuthorizationServer";
    public const string IdentityConnectionStringName = "Identity";
    public const string MailConnectionStringName = "Mail";
    public const string SettingsConnectionStringName = "Settings";
    public const string JobsConnectionStringName = "Jobs";
    public const string TenantsConnectionStringName = "Tenants";
    public const string DefaultConnectionStringName = "Default";

    public const string McpEndpoint = "/mcp";

    public static readonly string FakePspWebhookSecretKey = ConfigurationPath.Combine(
        FakePspOptions.Section,
        nameof(FakePspOptions.WebhookSecret));

    public static string ConnectionString(IConfiguration configuration, string name)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return configuration.GetConnectionString(name) ?? configuration.GetConnectionString(DefaultConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Connection string '{name}' (or '{DefaultConnectionStringName}') is missing.");
    }

    public static readonly string[] Cultures = ReadCultures(Path.Combine(AppContext.BaseDirectory, "languages.json"));

    private static string[] ReadCultures(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var root = document.RootElement;
        return [
            root.GetProperty("base").GetString()!,
            .. root.GetProperty("extra").EnumerateArray().Select(language => language.GetString()!)
        ];
    }
}
