namespace Moderato.WebPush;

/// <summary>The identity of the app towards push services (VAPID, RFC 8292).</summary>
public sealed class WebPushOptions
{
    /// <summary>The configuration section.</summary>
    public const string SectionName = "Moderato:WebPush";

    /// <summary>The public key (base64url); the browser needs it to subscribe. Make it with
    /// <see cref="VapidKeys.Generate"/>.</summary>
    public string PublicKey { get; set; } = "";

    /// <summary>The private key (base64url). A secret: keep it in the secret store, never in a repository.</summary>
    public string PrivateKey { get; set; } = "";

    /// <summary>Who to contact about misuse: a <c>mailto:</c> or <c>https:</c> address.</summary>
    public string Subject { get; set; } = "";
}
