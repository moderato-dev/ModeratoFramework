# Platform

## Build
- `Moderato.Sdk`: net11.0, nullable, warnings as errors, `AnalysisLevel` latest-all, `.globalconfig`, central package management, lock files (`packages.lock.json`, locked mode in CI).
- `Moderato.Analyzers` added automatically by the SDK. Opt out per project with `<ModeratoAnalyzers>false</ModeratoAnalyzers>`, only with a reason in the project file and human approval.
- xUnit v3 test project: `<OutputType>Exe</OutputType>` + `<IsTestProject>true</IsTestProject>`.
- Small `.editorconfig` for formatting only. Library analyzers on; SonarQube in CI + IDE (connected mode).

## Local environment (ADR-0017)
- Devcontainer in every project: one container, no Docker inside (no Docker-in-Docker). SQL Server on demand: `eval "$(bash scripts/dev/start-sql.sh)"` sets `MODERATO_TEST_SQL`.
- Test SQL Server: `MODERATO_TEST_SQL` → Testcontainers (Docker daemon) → the test fails with a message. Never skipped silently.
- On a Docker host: `compose.yaml` (`sql`, profile `servicebus`, profile `telemetry`); the app runs with `dotnet run`, settings from appsettings and user secrets. No Aspire.
- Slow tests (`[Trait("Category", "slow")]`, SQL Server) are off by default: `dotnet test -p:ModeratoSlowTests=true`.

## Packages (ADR-0006)
- Not used: MediatR, AutoMapper, FluentValidation, FluentAssertions, Duende, Polly directly, ArchUnitNET/NetArchTest. New package or major upgrade → human.
- Moderato packages: per-layer `Moderato.Layer.*` or individual packages; Domain(.Shared) only BCL-only packages. Versions come from the SDK, never set in a project.

## Style
- One class per file; booleans `Is`/`Has`/`Can`/`Was`/`Had`; auto-properties, `field` for setter checks. XML docs on public types (summary, params, returns).

## Async
- `CancellationToken` everywhere (CA2016). No `ConfigureAwait(false)` in ASP.NET Core; yes in reusable libraries.

## Time
- `TimeProvider` only. `DateTimeOffset` UTC with offset, ISO 8601 in the API. `DateOnly` without time.
- Future/recurring times: also the IANA zone (`Europe/Brussels`). Display zone: global → tenant → user.

## Configuration and DI
- Options pattern + data annotations: one class per section, `public const string Section = "<Module>:<Name>"`, `services.AddOptions<X>().BindConfiguration(X.Section).ValidateOnStart()`. App Configuration per environment, Key Vault, user secrets locally.
- No magic strings: a choice is an enum (bound case-insensitively; an unknown value fails at start), a key is `ConfigurationPath.Combine(X.Section, nameof(X.Property))` (tests' `WithSetting` too). Needed while the host is built (adapter choice): `GetSection(X.Section).Get<X>()`, e.g. the host's `WebHostOptions.Read`.
- Connection strings are read lazily (when the DbContext is built): build-time OpenAPI generation starts `Program` without them.
- Handlers, repositories scoped; singleton only if stateless and thread-safe. `ValidateScopes` + `ValidateOnBuild` always (`AddModeratoServiceDefaults`).
- Adapters (messaging transport, jobs adapter) are chosen by configuration in the host ([messaging.md](messaging.md), [jobs.md](jobs.md)).

## Operations
- `/health/live`, `/health/ready`; details internal only. Strict timeouts, body size, graceful shutdown, security headers, CORS, rate limits: `Moderato.ServiceDefaults`.
- BenchmarkDotNet for hot code; load tests (k6 / Azure Load Testing) on key flows before release.

## Authorization
- Permission = policy (`AddPermissions`), `RequireAuthorization(permission)`; granularity and names: ADR-0039 ([api.md](api.md)); roles map to permissions per project (BFF: `Moderato:Bff:RolePermissions`; `JwtBearer` has no such mapping: policies check the `permission` claim, so the token must carry it, or add a claims transformation that applies the same role map). Resource-based in the handler: `IAuthorizationService.CanAsync` + a resource `AuthorizationHandler` ([api.md](api.md)); in a message or job `ICurrentUser.Principal` carries the user ID only, never permissions. IdP per project.
