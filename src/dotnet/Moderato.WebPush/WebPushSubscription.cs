namespace Moderato.WebPush;

/// <summary>What the browser hands over when a user allows push (<c>PushSubscription.toJSON()</c>).</summary>
/// <param name="Endpoint">The address of the browser's push service; it is checked before use.</param>
/// <param name="P256dh">The public key of the browser (base64url, 65 bytes uncompressed P-256).</param>
/// <param name="Auth">The auth secret of the browser (base64url, 16 bytes).</param>
public sealed record WebPushSubscription(string Endpoint, string P256dh, string Auth);
