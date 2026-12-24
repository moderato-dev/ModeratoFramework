using System.Text.Json;

namespace Moderato.Modules.AuthorizationServer;

// What is stored with a client that registered itself. ReadAgainAt: when its metadata document is read again.
internal sealed record SelfRegistration(ClientSource Source, DateTimeOffset RegisteredAt, DateTimeOffset? ReadAgainAt)
{
    private const string Property = "moderato_self_registration";

    public static SelfRegistration? In(IReadOnlyDictionary<string, JsonElement> properties) =>
        properties.TryGetValue(Property, out var value) ? value.Deserialize<SelfRegistration>() : null;

    public static void Remove(IDictionary<string, JsonElement> properties) => properties.Remove(Property);

    public void AddTo(IDictionary<string, JsonElement> properties) =>
        properties[Property] = JsonSerializer.SerializeToElement(this);
}
