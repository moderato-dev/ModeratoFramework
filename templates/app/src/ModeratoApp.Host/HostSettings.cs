using System.Text.Json;

namespace ModeratoApp.Host;

public static class HostSettings
{
    public const string ConnectionStringsSection = "ConnectionStrings";
    public const string AuditConnectionStringName = "Audit";
    public const string IdentityConnectionStringName = "Identity";
    public const string JobsConnectionStringName = "Jobs";
#if (tenantDb)
    public const string TenantsConnectionStringName = "Tenants";
#endif
#if (aiClients)
    public const string AuthorizationServerConnectionStringName = "AuthorizationServer";
#endif
    public const string DefaultConnectionStringName = "Default";
#if (authLocal)
    public const string KeyVaultUriKey = "KeyVault:Uri";
    public const string PasswordPepperKey = "Moderato:Identity:Passwords:Peppers:v1";
#endif
#if (aiClients)
    public const string McpEndpoint = "/mcp";
#endif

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
