namespace Moderato.AspNetCore.Endpoints;

/// <summary>
/// Endpoint metadata of a <c>GET</c> the browser opens itself, from a link or an image: it cannot add headers there, so
/// the BFF checks <c>Sec-Fetch-Site</c> instead of <c>X-CSRF</c> (ADR-0026). File downloads carry it.
/// </summary>
public sealed class OpenedByBrowserMetadata
{
    private OpenedByBrowserMetadata()
    {
    }

    /// <summary>The one instance.</summary>
    public static OpenedByBrowserMetadata Instance { get; } = new();
}
