# Moderato.WebPush

Encrypts (RFC 8291, RFC 8188), signs (VAPID, RFC 8292) and sends (RFC 8030) web push messages. Only .NET's own crypto classes, no other packages (ADR-0071). The push channel of notifications (#358) uses it.

## Install
1. `<PackageReference Include="Moderato.WebPush" />`
2. `services.AddModeratoWebPush(o => configuration.GetSection(WebPushOptions.SectionName).Bind(o))`

## Use
```csharp
// Once per app: make the keys, keep the private key in the secret store.
var keys = VapidKeys.Generate();   // keys.PublicKey -> the browser, keys.ExportPrivateKey() -> secret store

// Per message (the subscription comes from the browser: endpoint, p256dh, auth).
var result = await client.SendTextAsync(subscription, json, new WebPushSendOptions { Urgency = WebPushUrgency.High }, ct);
if (result.Outcome == WebPushOutcome.SubscriptionGone)
    await subscriptions.RemoveAsync(subscription, ct);   // 404/410: the user removed it
```

## Configure
|Setting (`Moderato:WebPush`)|Default|Meaning|
|-|-|-|
|`PublicKey`, `PrivateKey`|none, required|VAPID key pair, base64url|
|`Subject`|none, required|`mailto:` or `https:` contact for the push service|

## Rules
- The endpoint comes from the browser: only `https` on port 443, never an internal address (checked as written and again after name resolution; IPv6 only global unicast, so NAT64, 6to4 and IPv4-compatible forms are out). No redirects, no proxy (`UseProxy=false`: with a proxy the check would see the proxy host; allow the push services at network level).
- A new sender key and salt for every message. One record, at most 3993 bytes of message.
- `404`/`410` is `SubscriptionGone`: the caller removes the subscription. `429`/`5xx` is `Failed` with `RetryAfter`.
- The private key is not in `ToString`, logs or error texts. Do not put it in a repository.
- Storing subscriptions and choosing who gets what is the push channel, not this package.
- Checked by hand, not in CI: a real push in Chromium (Chrome for Testing 148, headed, persistent profile; the service worker got the decrypted text). Firefox and Safari: not run.
