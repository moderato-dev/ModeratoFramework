using System.Text.Json;
using OpenIddict.EntityFrameworkCore.Models;

namespace Moderato.Modules.AuthorizationServer;

// The tenant a connection was made in, kept on its authorization.
internal static class ConnectionTenants
{
    private const string Property = "moderato_connection_tenant";

    public static void Set(IDictionary<string, JsonElement> properties, string? tenantId)
    {
        if (tenantId is not null)
            properties[Property] = JsonSerializer.SerializeToElement(tenantId);
    }

    public static string? In(IReadOnlyDictionary<string, JsonElement> properties) =>
        properties.TryGetValue(Property, out var value) ? value.GetString() : null;

    public static string? Of(OpenIddictEntityFrameworkCoreAuthorization<Guid> row) =>
        row.Properties is null
            ? null
            : In(JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(row.Properties)!);
}
