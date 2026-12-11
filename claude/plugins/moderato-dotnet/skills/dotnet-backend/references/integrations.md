# Integrations

## Ports and adapters
- Domain defines the contract in its own terms; adapter in `<M>.Infrastructure.<Integration>`.
- Transport, call count, HttpClients, auth and retries stay in the adapter.
- Several adapters per contract allowed (e.g. one per accounting package in SaaS).

## Errors and resilience
- Functional error (external 404 = doesn't exist) → result. Transient → retry, then exception.
- `Moderato.Http` (over `Microsoft.Extensions.Http.Resilience`): resilience defaults, trace/tenant propagation, token `DelegatingHandler` base; retries only idempotent calls or calls with an idempotency key. Adapter example: `Banking.Infrastructure.Sanctions`; settings `Moderato:Http:Clients:<kebab-name>:BaseAddress` (the host refuses to start without it).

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
|API key|Simple services|Key Vault secret|
|mTLS|Government, banks|Key Vault certificate on `HttpClientHandler`|

No Duende packages by default.
