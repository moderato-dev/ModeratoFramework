# Integrations

## Ports and adapters
- Domain defines the contract in its own terms; adapter in `<M>.Infrastructure.<Integration>`.
- Transport, call count, HttpClients, auth and retries stay in the adapter.
- Several adapters per contract allowed (e.g. one per accounting package in SaaS).

## Errors and resilience
- Functional error (external 404 = doesn't exist) → result. Transient → retry, then exception.
- `Moderato.Http` (over `Microsoft.Extensions.Http.Resilience`): resilience defaults, trace/tenant propagation, token `DelegatingHandler` base; retries only idempotent calls or calls with an idempotency key. Adapter example: `Banking.Infrastructure.Sanctions`; settings `Moderato:Http:Clients:<kebab-name>:BaseAddress` (the host refuses to start without it, except during the build-time OpenAPI run).

- A side effect from a subscriber: the message can be delivered again after the external call but before the inbox commits. Where the provider supports an idempotency key, pass `MessageContext.MessageId` through the port (`request.WithIdempotencyKey(messageId.ToString())`): the same on every delivery, so the provider does it once. More calls per message: a suffix per call (`$"{messageId}-refund"`). A key from the aggregate (`refund-<paymentId>`) is right when the effect may happen once ever, also across messages. No support: look the effect up by our reference first, or accept and document the rare repeat.

## Inbound webhooks
- Endpoint in the adapter's project (or an Api seam it registers), not on the domain port: the signature header name and scheme are transport details and stay out of the domain (`IPaymentProvider` has no `SignatureHeader`). Verify the signature over the raw body first: bad signature 401 without detail.
- Deduplicate by the provider's event ID (our inbox only knows our own message IDs): keep processed IDs on the aggregate (or a table) and answer 200 for a repeat.
- Unknown payment or merchant: 200 and a log (a non-2xx makes the provider retry for days); concurrency conflict: 409 so the provider retries.
- Late success: the provider reports a payment for an order that expired or was cancelled meanwhile. The money exists, so record the payment as succeeded, let the order module reject it (`order-payment-rejected`) and refund through the port; never drop the event.

## Identity to external services
- Never forward our own token. Token added by a `DelegatingHandler` reading the scoped user context.
- Never tokens in messages/outbox: pass the user ID; adapter gets a token.
- Connected accounts (OAuth): refresh tokens encrypted (Data Protection, keys in Key Vault) behind a port.

|Method|When|.NET|
|-|-|-|
|Managed identity|Azure resources, own APIs in Azure|`DefaultAzureCredential`|
|Client credentials|External API trusts our app|`Microsoft.Identity.Web` (Entra) or own handler + HybridCache|
|On-behalf-of|Downstream needs the user, Entra|`IDownstreamApi`|
|Token exchange (RFC 8693)|Same, other IdP|Own handler|
|Auth code + refresh|User/tenant connects own account|ASP.NET Core OAuth handler|
|API key|Simple services|Key Vault secret; one per tenant: a [secret setting](settings-secrets.md)|
|mTLS|Government, banks|Key Vault certificate on `HttpClientHandler`|

No Duende packages by default.
