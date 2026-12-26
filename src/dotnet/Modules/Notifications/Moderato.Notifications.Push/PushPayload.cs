using System.Text;
using System.Text.Json;

namespace Moderato.Notifications.Push;

/// <summary>What the service worker receives: it shows <c>title</c> and <c>body</c>, and opens <c>url</c> when the
/// user taps the notification.</summary>
/// <param name="Id">The notification.</param>
/// <param name="TypeKey">The type.</param>
/// <param name="Title">The title.</param>
/// <param name="Body">The body; empty for the neutral text.</param>
/// <param name="Url">The detail screen of the notification, an app path.</param>
public sealed record PushPayload(
    Guid Id,
    string TypeKey,
    string Title,
    string Body,
    Uri Url
)
{
    private const int MaxBytes = 3900;

    internal byte[] ToBytes()
    {
        var payload = this;
        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload, JsonSerializerOptions.Web);
        while (bytes.Length > MaxBytes && payload.Body.Length > 0)
        {
            payload = payload with { Body = payload.Body[..(payload.Body.Length / 2)] };
            bytes = JsonSerializer.SerializeToUtf8Bytes(payload, JsonSerializerOptions.Web);
        }

        return bytes.Length <= MaxBytes
            ? bytes
            : Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload with { Title = "…" }, JsonSerializerOptions.Web));
    }
}
