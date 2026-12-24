using System.Text.Json;
using Payments.Infrastructure.FakePsp;

namespace Ticketing.Host;

public static class HostSettings
{
    public const string ConnectionStringsSection = "ConnectionStrings";
    public const string AuditConnectionStringName = "Audit";
    public const string IdentityConnectionStringName = "Identity";
    public const string SettingsConnectionStringName = "Settings";
    public const string JobsConnectionStringName = "Jobs";
    public const string DefaultConnectionStringName = "Default";

    public static readonly string FakePspWebhookSecretKey = ConfigurationPath.Combine(
        FakePspOptions.Section,
        nameof(FakePspOptions.WebhookSecret));

    // Role of the identity provider → roles of the app; any other value grants nothing (ADR-0062).
    public static readonly IReadOnlyDictionary<string, string[]> RoleMap = new Dictionary<string, string[]>
    {
        ["admin"] = ["admin"],
        ["platform-admin"] = ["platform-admin"],
        ["viewer"] = ["viewer"],
    };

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
