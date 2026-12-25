using System.Text.Json;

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

    // A cheap test on the stored text, for a query; check the result with In.
    public static bool MayBeIn(string? stored, string tenantId) =>
        stored?.Contains(tenantId, StringComparison.Ordinal) == true;
}
