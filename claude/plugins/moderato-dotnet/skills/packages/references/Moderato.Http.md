# Moderato.Http

Outbound HTTP for integration adapters (`<M>.Infrastructure.<Integration>`): a typed client with the reliability rules of ADR-0021 and the identity rules of [integrations](../../dotnet-backend/references/integrations.md). No Polly types in the public API.

## Install
1. `<PackageReference Include="Moderato.Http" />`
2. `services.AddModeratoHttpClient<TClient>("payments", options => ...)` in the adapter's registration; add authentication on the result.

## Use
```csharp
// The adapter implements the domain port; the client is its only HTTP dependency
services.AddModeratoHttpClient<PaymentsGateway>("payments", options => options.BaseAddress = new Uri("https://api.partner.example/v2/"))
        .AddOutboundTokenAuthentication();          // our app's token: IOutboundTokenProvider from DI

services.AddModeratoHttpClient<MailGateway>("mail")  // BaseAddress from Moderato:Http:Clients:mail
        .AddApiKeyAuthentication("X-Api-Key", sp => sp.GetRequiredService<IConfiguration>()["Mail:ApiKey"]!);

// POST is not retried unless it carries a key; the same key is sent on every attempt
using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("charges", UriKind.Relative)).WithIdempotencyKey("charge-42");

// Internal service only (IsContextPropagated = true): user, tenant, origin, audit scope, culture
request.WithContext(contextPropagator);
```

## Behaviour
|Case|Result|
|-|-|
|GET, HEAD, PUT, DELETE, OPTIONS: 5xx, 408, 429, dropped connection, attempt timeout|Retried up to `MaxRetryAttempts`: exponential backoff + jitter|
|POST, PATCH without `Idempotency-Key`|Never retried|
|POST, PATCH with `Idempotency-Key` (`WithIdempotencyKey`, or `IsIdempotencyKeyAdded`)|Retried like an idempotent call, same key on all attempts. `WithIdempotencyKey` sends it quoted (IETF draft). A provider that wants it bare: `request.Headers.Add("Idempotency-Key", key)`, retried the same|
|4xx other than 408/429|Returned at once (functional answer: the adapter maps 404 to a result)|
|Failures exceed `CircuitBreakerFailureRatio` in the sampling window|Circuit opens: `OutboundCircuitOpenException` (an `HttpRequestException`), nothing sent, probe after `BreakDuration`|
|Total timeout exceeded|`TimeoutException`|
|Caller cancels|`OperationCanceledException`, not retried|
|Request carries `Authorization` and a token handler is added|Replaced: the incoming user's token is never forwarded|
|Third-party client (default)|Sends W3C `traceparent`/`tracestate` only; `baggage`, `user-id`, `system-actor`, `triggered-by-user-id`, `tenant-id`, `origin-*`, `audit-scope-*`, `culture`, `ui-culture` are removed|
|`IsContextPropagated = true`|Those headers and baggage pass; `WithContext` adds them (trace headers come from HttpClient)|
|Token handler|Asks `IOutboundTokenProvider` on every attempt (an expired token is replaced); `OutboundToken` prints without its value|

Handler order: failure translation, idempotency key, resilience (retry, breaker, attempt timeout), context policy, your authentication handlers, network. The context handler cannot see the request scope (handlers live in the factory's scope): the adapter calls `WithContext(IContextPropagator)` itself.

## Configure
`Moderato:Http:Clients:{name}` (`ModeratoHttpClientOptions`); code defaults first, configuration overrides; validated on start.
|Setting|Default|Meaning|
|-|-|-|
|`BaseAddress`|required|Absolute; `https` outside Development; no credentials|
|`TotalTimeout`|30 s|Whole call incl. retries|
|`AttemptTimeout`|10 s|One attempt; shorter than total|
|`MaxRetryAttempts`|3|0 to 10; 0 = no retries|
|`RetryDelay`|500 ms|Backoff base (doubles, jitter)|
|`CircuitBreakerFailureRatio`|0.5|0 to 1|
|`CircuitBreakerMinimumThroughput`|10|Calls before the circuit can open|
|`CircuitBreakerSamplingDuration`|30 s|At least 2 × `AttemptTimeout`|
|`CircuitBreakerBreakDuration`|15 s|Open time before a probe|
|`IsContextPropagated`|false|Internal services only|
|`IsIdempotencyKeyAdded`|false|Add a key to POST/PATCH without one|

## Testing
- Replace the network: `services.AddHttpClient("payments").ConfigurePrimaryHttpMessageHandler(() => fake)` after registration (last wins).
- The total and attempt timeouts, backoff and circuit run on the registered `TimeProvider` (`FakeTimeProvider`): move the fake clock, never wait.

## Rules
- [Integrations: ports, adapters, identity](../../dotnet-backend/references/integrations.md)
- [Observability: no baggage to third parties](../../../../moderato-engineering/skills/observability/SKILL.md)
