using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Moderato.Modules.AuthorizationServer;

// Every level must let the client in, so a tenant can only narrow what the platform allows.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class McpClientAccess(
    IOptionsMonitor<McpClientSettings> settings
)
{
    public McpClientPolicy PlatformPolicy => settings.CurrentValue.Policy!.Value;

    public bool IsAllowed(McpClient client, string? tenantId) =>
        IsAllowedAt(settings.CurrentValue, client)
        && (tenantId is null || IsAllowedAt(settings.Get(tenantId), client));

    public bool IsVerified(McpClient client) => IsVerifiedAt(settings.CurrentValue, client);

    private static bool IsAllowedAt(McpClientSettings level, McpClient client) => level.Policy switch
    {
        McpClientPolicy.All => true,
        McpClientPolicy.VerifiedOnly => IsVerifiedAt(level, client),
        McpClientPolicy.NamedProducts =>
            IsVerifiedAt(level, client) && level.NamedClients.Contains(client.ClientId, StringComparer.Ordinal),
        _ => false,
    };

    // The name of a client that posted its registration proves nothing, whatever the lists say.
    private static bool IsVerifiedAt(McpClientSettings level, McpClient client) => client.Source switch
    {
        ClientSource.App => true,
        ClientSource.MetadataDocument => level.VerifiedClients.Contains(client.ClientId, StringComparer.Ordinal),
        _ => false,
    };
}

internal sealed record McpClient(string ClientId, ClientSource Source)
{
    // Null: another kind of application, so the choices for MCP clients are not about it.
    public static McpClient? In(string clientId, IReadOnlyDictionary<string, JsonElement> properties) =>
        ApplicationKinds.In(properties) == ApplicationKind.McpClient
            ? new McpClient(clientId, SelfRegistration.In(properties)?.Source ?? ClientSource.App)
            : null;
}

internal enum ClientSource
{
    App,
    MetadataDocument,
    Registration,
}
