using System.Text.Json.Serialization;

namespace Moderato.Modules.AuthorizationServer;

/// <summary>Which AI products (MCP clients) may connect: the settings of the platform and of each tenant
/// (<c>Moderato:AuthorizationServer:McpClients</c>, ADR-0058). A client connects only when the values of the platform
/// and those of the tenant both allow it, so a tenant can only be stricter.</summary>
public sealed class McpClientSettings
{
    /// <summary>The configuration section.</summary>
    public const string Section = $"{AuthorizationServerDefaults.SectionName}:McpClients";

    internal const int ClientIdMaxLength = 100;

    /// <summary>Which clients may connect. Required, no default.</summary>
    public McpClientPolicy? Policy { get; set; }

    /// <summary>The allow-list: client IDs of products the app knows to be real (<see cref="KnownMcpClients"/>). A
    /// product that registers itself has the address of its metadata document as client ID.</summary>
    public IReadOnlyList<string> VerifiedClients { get; set; } = [];

    /// <summary>The client IDs that <see cref="McpClientPolicy.NamedProducts"/> lets in. One that registers itself must
    /// be in <see cref="VerifiedClients"/> too.</summary>
    public IReadOnlyList<string> NamedClients { get; set; } = [];

    internal static bool IsClientId(string clientId) =>
        clientId.Length is > 0 and <= ClientIdMaxLength && !clientId.Any(char.IsWhiteSpace);
}

/// <summary>Which MCP clients may connect.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<McpClientPolicy>))]
public enum McpClientPolicy
{
    /// <summary>None.</summary>
    None,

    /// <summary>Only the products in <see cref="McpClientSettings.NamedClients"/>.</summary>
    NamedProducts,

    /// <summary>The products on the allow-list and the ones the app registered itself.</summary>
    VerifiedOnly,

    /// <summary>Every client, also one nobody knows: it is shown as not verified.</summary>
    All,
}

/// <summary>Client IDs of products that publish their own metadata document, for
/// <see cref="McpClientSettings.VerifiedClients"/>.</summary>
public static class KnownMcpClients
{
    /// <summary>Claude Code.</summary>
    public const string ClaudeCode = "https://claude.ai/oauth/claude-code-client-metadata";

    /// <summary>Claude on the web, desktop and mobile; it needs a public address of the app.</summary>
    public const string Claude = "https://claude.ai/oauth/mcp-oauth-client-metadata";

    /// <summary>Codex.</summary>
    public const string Codex = "https://chatgpt.com/oauth/codex/client.json";
}

/// <summary>The permissions of the authorization server.</summary>
public static class AuthorizationServerPermissions
{
    /// <summary>Changes the settings of the platform; only for platform operators.</summary>
    public const string SettingsManagePlatform = "authorization-server.settings.manage-platform";

    /// <summary>Changes the settings of the own tenant.</summary>
    public const string SettingsManageTenant = "authorization-server.settings.manage-tenant";

    /// <summary>Lists the applications, connections and personal keys of the own tenant.</summary>
    public const string ConnectionsRead = "authorization-server.connections.read";

    /// <summary>Ends connections and personal keys of the own tenant.</summary>
    public const string ConnectionsEnd = "authorization-server.connections.end";

    /// <summary>Lists the applications, connections and personal keys of every tenant; only for platform operators.
    /// </summary>
    public const string ConnectionsReadPlatform = "authorization-server.connections.read-platform";

    /// <summary>Ends connections and personal keys in every tenant; only for platform operators.</summary>
    public const string ConnectionsEndPlatform = "authorization-server.connections.end-platform";

    /// <summary>The permissions for platform roles.</summary>
    public static IReadOnlyList<string> Platform { get; } =
        [SettingsManagePlatform, ConnectionsReadPlatform, ConnectionsEndPlatform];

    /// <summary>The permissions for the admins of a tenant.</summary>
    public static IReadOnlyList<string> Tenant { get; } = [SettingsManageTenant, ConnectionsRead, ConnectionsEnd];

    /// <summary>Every permission.</summary>
    public static IReadOnlyList<string> All { get; } = [.. Platform, .. Tenant];
}
