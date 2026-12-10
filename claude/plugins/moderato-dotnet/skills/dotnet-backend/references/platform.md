# Platform

## Build
- `Moderato.Sdk`: nullable, warnings as errors, `AnalysisLevel` latest-all, `.globalconfig`, central package management.
- `Moderato.Analyzers` added automatically by the SDK. Opt out per project with `<ModeratoAnalyzers>false</ModeratoAnalyzers>`, only with a reason in the project file and human approval.
- Library analyzers on; SonarQube in CI + SonarQube for IDE (connected mode).
- Small `.editorconfig` for formatting only.

## Packages (ADR-0006)
- Not used: MediatR, AutoMapper, FluentValidation, FluentAssertions, Duende, Polly directly, ArchUnitNET/NetArchTest. New package or major upgrade → human.
- Moderato packages: per-layer `Moderato.Layer.*` or individual packages; Domain(.Shared) only BCL-only packages.

## Style
- One class per file; booleans `Is`/`Has`/`Can`; auto-properties, `field` for setter checks.

## Async
- `CancellationToken` everywhere (CA2016). No `ConfigureAwait(false)` in ASP.NET Core; yes in reusable libraries.

## Time
- `TimeProvider` only. `DateTimeOffset` UTC with offset, ISO 8601 in the API. `DateOnly` without time.
- Future/recurring times: also the IANA zone (`Europe/Brussels`).
- Display zone: global → tenant → user (most specific wins).

## Configuration and DI
- Options pattern + data annotations + `ValidateOnStart`. App Configuration per environment, Key Vault, user secrets locally.
- Handlers, repositories scoped; singleton only if stateless and thread-safe. `ValidateScopes` + `ValidateOnBuild` always.

## Operations
- `/health/live`, `/health/ready`; details internal only.
- Strict timeouts, body size, graceful shutdown; `Idempotency-Key`; idempotent handlers.
- BenchmarkDotNet for hot code; load tests (k6 / Azure Load Testing) on key flows before release.

## Authorization
- ASP.NET Core policies, `RequireAuthorization`. Permissions on roles (ABP-style; permission = policy). Resource-based via `IAuthorizationService`. IdP per project.
