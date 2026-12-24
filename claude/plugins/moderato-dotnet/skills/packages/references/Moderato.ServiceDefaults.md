# Moderato.ServiceDefaults

What every Moderato host needs, in one call: OpenTelemetry, per-request log buffering, health checks, a validated container, request limits, security headers, CORS and rate limit policies. No Aspire, no service discovery (ADR-0017).

## Install
1. `<PackageReference Include="Moderato.ServiceDefaults" />` (or via `Moderato.Layer.Host`)
2. `builder.AddModeratoServiceDefaults()`, `app.UseModeratoServiceDefaults()`, `app.MapModeratoHealthEndpoints()`

## Use
```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddModeratoServiceDefaults(options => options.Cors.AllowedOrigins = ["https://app.example.com"]);
builder.Services.AddHealthChecks().AddReadinessCheck<BankingDatabaseCheck>("banking-db");   // module registrations
// ... AddModeratoContext, AddModeratoMultiTenancy, AddModeratoAuditing, modules, AddProblemDetails ...

var app = builder.Build();
app.UseModeratoServiceDefaults();     // buffer flush, security headers, CORS, rate limiter, request timeout, body limit
app.UseExceptionHandler();            // after the defaults: a thrown exception is a 500 that flushes the buffer
app.UseAuthentication();
app.UseAuthorization();
// tenant, auditing, idempotency middleware: order in each package doc
app.MapModeratoHealthEndpoints();     // /health/live, /health/ready
app.MapPost("/files", Upload).WithMaxRequestBodySize(50_000_000).WithLongRequestTimeout();
app.MapGet("/accounts/available", Check).RequireRateLimiting(ModeratoPolicies.StrictRateLimit);
app.Run();
```

A secret two processes of the app share (a webhook signature with a local stand-in): the same line in both.
```csharp
builder.AddModeratoSharedSecret("Payments:FakePsp:WebhookSecret");
```

## Behaviour
|Area|Result|
|-|-|
|Container|`ValidateScopes` + `ValidateOnBuild` in every environment (a captive scoped service stops the host)|
|Clock|`TimeProvider.System` unless the app registered one first|
|Package without its line (ADR-0063)|A `Moderato.*` package marked as opening a door is in the app, but its `Add…()` line was not called: one warning at start names the package and the line. The feature stays off. Add the line or remove the package. How a package is marked: `src/README.md`, New package|
|Tracing|Sources `Moderato.Context`, `Moderato.Messaging`, `Moderato.Jobs` (constants, not strings), ASP.NET Core (health probes excluded), HttpClient, SqlClient (no statement text)|
|Metrics|Meters `Moderato.Messaging`, `Moderato.Jobs`, `Moderato.Files`, ASP.NET Core, HttpClient, runtime|
|Logs|OpenTelemetry logger (formatted message, scopes)|
|Exporters|OTLP when `OTEL_EXPORTER_OTLP_ENDPOINT` is set (standard `OTEL_*` variables); Azure Monitor when `APPLICATIONINSIGHTS_CONNECTION_STRING` is set; both optional|
|Log buffering|Trace/Debug (`BufferedLevel`) buffered per request, dropped on success; flushed on an unhandled exception or status >= `FlushFromStatusCode` (400: 4xx recorded, 500 always). Information and up are never buffered. Outside a request, and while its services are disposed after the response, Trace/Debug are dropped (global buffer)|
|Log levels|When `Logging:LogLevel:Default` is not configured: Trace for the app, Information for `Microsoft`/`System`. An app that configures levels must allow Debug/Trace for its own categories, or nothing reaches the buffer|
|`/health/live`|Process is up, runs no check|
|`/health/ready`|Checks tagged `ModeratoHealth.ReadyTag` (`AddReadinessCheck`); 503 when unhealthy|
|Health body|`Healthy`, `Degraded` or `Unhealthy` only; never names, descriptions or exceptions; anonymous, no rate limit, no timeout, no span|
|App version (ADR-0046)|`ServiceVersion` → OpenTelemetry `service.version` and the `Moderato-App-Version` header (`ModeratoAppVersion.HeaderName`) on every response, `/health/*` included; the shell compares it with its build version|
|Shared secret|`AddModeratoSharedSecret(key)`. Development: a missing one is generated once into the user secrets (`UserSecretsId`, `dotnet-<solution name>` in the app's `Directory.Build.props`), so every process reads the same value. Any other environment: a missing one fails the start, naming the key. A configured value always wins|
|Headers|`X-Content-Type-Options`, `Content-Security-Policy`, `Permissions-Policy`, `Referrer-Policy`, HSTS (HTTPS, not Development); an endpoint's own value wins|
|CSP|API responses: `ContentSecurityPolicy` (nothing loads). HTML pages (`text/html`, e.g. the SPA index the host serves): `HtmlContentSecurityPolicy` (same-origin scripts, styles, images, fonts, API calls; inline styles, no inline scripts or `eval`; never framed). An API-only host never sends the HTML policy. `/scalar` sends its own (a nonce per request, `Moderato.AspNetCore.OpenApi`)|
|CORS|Only the configured origins (wildcards refused at start); none configured = no CORS|
|Limits|An endpoint's own body limit: `WithMaxRequestBodySize`, or native `IRequestSizeLimitMetadata`. Request timeout 504; body over the limit 413 (`Content-Length`, else the server's body-size feature); shutdown timeout. 413, 429 and 504 carry a Problem Details body when the host registered `AddProblemDetails` (they run before the status code pages)|
|Rate limit|Default per user (else IP): 429 + `Retry-After`; only requests that match an endpoint count (the built frontend's files and client-side routes do not); `StrictRateLimit` policy for login and uniqueness checks|

## Configure
`Moderato:ServiceDefaults` (`ModeratoServiceDefaultsOptions`); code defaults first, configuration overrides; validated on start.
|Setting|Default|
|-|-|
|`ServiceName`|`OTEL_SERVICE_NAME`, else the application name|
|`ServiceVersion`|Informational version of the entry assembly (MinVer: the git tag) without `+metadata`|
|`Limits.RequestTimeout` · `LongRequestTimeout`|30 s · 5 min|
|`Limits.MaxRequestBodySize` · `ShutdownTimeout`|1 MiB · 30 s|
|`SecurityHeaders.ContentSecurityPolicy` · `HtmlContentSecurityPolicy`|`default-src 'none'; frame-ancestors 'none'` · same-origin SPA policy (see CSP)|
|`SecurityHeaders.PermissionsPolicy` · `ReferrerPolicy` · `HstsMaxAge`|all features off · `no-referrer` · 365 days|
|`Cors.AllowedOrigins` · `AllowedHeaders` · `ExposedHeaders` · `AllowedMethods`|none · incl. `Idempotency-Key`, `If-Match` · `ETag`, `Location`, `Retry-After`, `Moderato-App-Version`, `Moderato-Environment` · incl. `QUERY`|
|`RateLimiting.IsEnabled` · `PermitLimit` · `Window`|true · 300 · 1 min|
|`RateLimiting.StrictPermitLimit` · `StrictWindow`|10 · 1 min|
|`LogBuffering.IsEnabled` · `BufferedLevel` · `FlushFromStatusCode` · `MaxBufferSizeInBytes`|true · Debug · 400 · 1 MiB|

## Testing
- In-test host: `WebApplication.CreateBuilder` + `UseTestServer()` + the three calls; add an exporter with `ConfigureOpenTelemetryTracerProvider` / `ConfigureOpenTelemetryMeterProvider` (a `BaseExporter<Activity>` on a `SimpleActivityExportProcessor`).
- Request timeouts run on the real clock; rate limit windows too (tests use permit limits, not time).
- Option validation is thread-safe: fixtures may start hosts in parallel (no warm-up of the validation attributes needed).

## Rules
- [Observability](../../../../moderato-engineering/skills/observability/SKILL.md)
- [Platform: config, DI, operations](../../dotnet-backend/references/platform.md)
- [API: limits](../../dotnet-backend/references/api.md)
- [Security configuration](../../../../moderato-azure/skills/azure-bicep/references/security-config.md)
