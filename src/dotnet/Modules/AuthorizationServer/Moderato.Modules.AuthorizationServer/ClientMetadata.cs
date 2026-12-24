using System.Text.Json;

namespace Moderato.Modules.AuthorizationServer;

// What a client says about itself (RFC 7591), in its own document or in a registration.
internal sealed record ClientMetadata(string? Name, IReadOnlyList<Uri> RedirectUris)
{
    public const int MaxBytes = 10 * 1024;

    private const int NameMaxLength = 100;

    // A program on the user's own computer listens on a port it picks when it starts.
    public bool IsNative => RedirectUris.Any(IsLoopback);

    // Text: why the client is refused.
    public static ClientMetadata? Read(JsonElement json, out string? problem)
    {
        problem = Problem(json, out var redirectUris);
        return problem is null ? new ClientMetadata(NameIn(json), redirectUris) : null;
    }

    public static string? TextIn(JsonElement json, string name) =>
        json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string? Problem(JsonElement json, out IReadOnlyList<Uri> redirectUris)
    {
        redirectUris = [];
        if (json.ValueKind != JsonValueKind.Object)
            return "The client metadata is not a JSON object.";

        if (!json.TryGetProperty("redirect_uris", out var uris)
            || uris.ValueKind != JsonValueKind.Array
            || uris.GetArrayLength() == 0)
            return "redirect_uris needs at least one address.";

        var read = uris.EnumerateArray().Select(RedirectUriIn).ToList();
        if (read.Contains(null))
            return "Every redirect address is https, or http on localhost, without a fragment.";

        redirectUris = [.. read.OfType<Uri>()];
        return Allows(json, "grant_types", "authorization_code") && Allows(json, "response_types", "code")
            ? null
            : "The client must use the authorization code flow.";
    }

    private static Uri? RedirectUriIn(JsonElement json) =>
        json.ValueKind == JsonValueKind.String
        && Uri.TryCreate(json.GetString(), UriKind.Absolute, out var uri)
        && uri.Fragment.Length == 0
        && uri.UserInfo.Length == 0
        && (uri.Scheme == Uri.UriSchemeHttps || IsLoopback(uri))
            ? uri
            : null;

    private static bool IsLoopback(Uri uri) => uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback;

    private static bool Allows(JsonElement json, string list, string value) =>
        !json.TryGetProperty(list, out var values)
        || (values.ValueKind == JsonValueKind.Array
            && values.EnumerateArray().Any(item => item.ValueKind == JsonValueKind.String && item.ValueEquals(value)));

    // Shown to people: no line breaks, direction marks or other invisible characters.
    private static string? NameIn(JsonElement json)
    {
        var name = string.Concat((TextIn(json, "client_name") ?? "").EnumerateRunes()
            .Where(rune => System.Text.Rune.GetUnicodeCategory(rune)
                is not (System.Globalization.UnicodeCategory.Control
                    or System.Globalization.UnicodeCategory.Format
                    or System.Globalization.UnicodeCategory.LineSeparator
                    or System.Globalization.UnicodeCategory.ParagraphSeparator))
            .Take(NameMaxLength)).Trim();
        return name.Length == 0 ? null : name;
    }
}
