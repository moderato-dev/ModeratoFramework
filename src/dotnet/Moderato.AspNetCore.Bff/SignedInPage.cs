using System.Security.Cryptography;
using System.Text;

namespace Moderato.AspNetCore.Bff;

/// <summary>
/// The page behind <see cref="BffDefaults.SignedInPath"/>; its one inline script is allowed by hash, nothing else runs
/// (ADR-0047).
/// </summary>
internal static class SignedInPage
{
    private const string Script =
        "var c=new BroadcastChannel('moderato-session');c.postMessage('signed-in');c.close();window.close();";

    public static readonly string ContentSecurityPolicy =
        "default-src 'none'; script-src "
        + $"'sha256-{Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(Script)))}'; frame-ancestors "
            + "'none'; base-uri 'none'";

    public const string Html = $"""
        <!doctype html>
        <html lang="en">
        <head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>Signed in</title></head>
        <body>
        <main>
        <h1>You are signed in</h1>
        <p>You can close this tab and continue where you were.</p>
        </main>
        <script>{Script}</script>
        </body>
        </html>
        """;
}
