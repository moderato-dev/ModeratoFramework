# Platform

## Build
- `Moderato.Sdk`: net11.0, nullable, warnings as errors, `AnalysisLevel` latest-all, `.globalconfig`, central package management, lock files (`packages.lock.json`, locked mode in CI).
- `Moderato.Analyzers` added automatically by the SDK. Opt out per project with `<ModeratoAnalyzers>false</ModeratoAnalyzers>`, only with a reason in the project file and human approval.
- xUnit v3 test project: `<OutputType>Exe</OutputType>` + `<IsTestProject>true</IsTestProject>`.
- Small `.editorconfig` for formatting only. Library analyzers on; SonarQube in CI + IDE (connected mode).

## Local environment (ADR-0017)
- Devcontainer in every project: one container, no Docker inside (no Docker-in-Docker). SQL Server on demand: `eval "$(bash scripts/dev/start-sql.sh)"` sets `MODERATO_TEST_SQL`. Mailpit (mail catcher) the same way: `eval "$(bash scripts/dev/start-mailpit.sh)"`, SMTP 1025, UI and API 8025 (compose service `mailpit`).
- Test SQL Server: `MODERATO_TEST_SQL` → Testcontainers (Docker daemon) → the test fails with a message. Never skipped silently.
- On a Docker host: `compose.yaml` (`sql`, profile `servicebus`, profile `telemetry`); the app runs with `dotnet run`, settings from appsettings and user secrets (`dotnet-<solution name>`, one store for all projects). `start-sql.sh` works there too: it starts `sql` and writes the local connection strings into the user secrets. No Aspire.
- No secret in git, also no development one; no scanner exceptions. Local sign-in: a public client (PKCE). A secret two processes share: `builder.AddModeratoSharedSecret("<key>")` in both (generated in Development, the start fails without it elsewhere).
- Slow tests (`[Trait("Category", "slow")]`, SQL Server) are off by default: `dotnet test -p:ModeratoSlowTests=true`.

## Packages (ADR-0006)
- Not used: MediatR, AutoMapper, FluentValidation, FluentAssertions, Duende, Polly directly, ArchUnitNET/NetArchTest. New package or major upgrade → human.
- Moderato packages: per-layer `Moderato.Layer.*` or individual packages; Domain(.Shared) only BCL-only packages. Versions come from the SDK, never set in a project.

## Style
- One class per file; booleans `Is`/`Has`/`Can`/`Was`/`Had`; auto-properties, `field` for setter checks.
- Comments: none by default. A `//` comment only for a hidden constraint, an invariant, a workaround (+ issue) or surprising-but-correct code; at most 2 sentences (2 lines), no history. XML docs (`<summary>`, `<example>`) only on the API contract: `*.Application.Contracts` and the `Domain.Shared` enums it exposes (they become the OpenAPI document); none on handlers, domain, endpoints, tests. Enforced: MOD0904 (length), MOD0905 (XML docs). A package others build on (`Moderato.*`) instead documents its public API, at most 5 lines per member, and nothing else.

## Code layout
Enforced by the build: IDE2001, MOD0108, MOD0901, MOD0902, MOD0903 (code fixes: `dotnet format analyzers --diagnostics MOD0108 MOD0901 MOD0902`, `dotnet format style --diagnostics IDE2001`).
- A method in blocks, a blank line between: load · act · save. A guard clause: the statement on its own line, then a blank line.
- Primary constructor (class, struct, record with more than 3 parameters): one parameter per line, `)` on its own line, base types after it, one per line.
- `Match`: one argument per line, named `success:` / `failure:`, `)` on its own line.
- Optional query filters: `.WhereIf(query.X is not null, r => r.X == query.X)` ([data-access.md](data-access.md)), never an `is { } x` pattern to fold a filter into one expression (MOD0404).
- Max line length 120 (`.editorconfig` `max_line_length`, MOD0903; no fix: wrap arguments or parameters one per line, a comment at a word, a long string in `+` parts). The content lines of a multi-line string are not checked.

```csharp
public sealed class SellOrderSeats(
    ISeatingRepository seatings,
    TimeProvider time
) : IIntegrationEventHandler<OrderPaidIntegrationEvent>
{
    public async Task<MessageOutcome> HandleAsync(
        OrderPaidIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        var seating = await seatings.GetAsync(integrationEvent.PerformanceId, cancellationToken);
        if (seating is null)
            return MessageOutcome.From(new SeatingErrors.NotFound(integrationEvent.PerformanceId));

        var sold = seating.Sell(integrationEvent.OrderId, integrationEvent.Seats, time);
        if (sold.IsFailure)
            return MessageOutcome.From(sold.Error);

        var saved = await seatings.SaveAsync(seating, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From
        );
    }
}
```

## Async
- `CancellationToken` everywhere (CA2016). No `ConfigureAwait(false)` in ASP.NET Core; yes in reusable libraries.

## Time
- `TimeProvider` only. `DateTimeOffset` UTC with offset, ISO 8601 in the API. `DateOnly` without time.
- Future/recurring times: also the IANA zone (`Europe/Brussels`). Display zone: global → tenant → user.

## Configuration and DI
- Options pattern + data annotations: one class per section, `public const string Section = "<Module>:<Name>"`, `services.AddOptions<X>().BindConfiguration(X.Section).ValidateOnStart()`. App Configuration per environment, Key Vault, user secrets locally.
- A value a platform or tenant admin changes while the app runs: a setting ([settings.md](settings.md)), not an own table.
- No magic strings: a choice is an enum (bound case-insensitively; an unknown value fails at start), a key is `ConfigurationPath.Combine(X.Section, nameof(X.Property))` (tests' `WithSetting` too). Needed while the host is built (adapter choice): `GetSection(X.Section).Get<X>()`, e.g. the host's `WebHostOptions.Read`.
- Connection strings are read lazily (when the DbContext is built): build-time OpenAPI generation starts `Program` without them.
- Handlers, repositories scoped; singleton only if stateless and thread-safe. `ValidateScopes` + `ValidateOnBuild` always (`AddModeratoServiceDefaults`).
- Adapters (messaging transport, jobs adapter) are chosen by configuration in the host ([messaging.md](messaging.md), [jobs.md](jobs.md)).

## Operations
- `/health/live`, `/health/ready`; details internal only. Strict timeouts, body size, graceful shutdown, security headers, CORS: `Moderato.ServiceDefaults`; rate limits per user and application: [Moderato.Hosting](../../packages/references/Moderato.Hosting.md#rate-limits).
- BenchmarkDotNet for hot code; load tests (k6 / Azure Load Testing) on key flows before release.

## Authorization
- Permission = policy (`AddPermissions`), `RequireAuthorization(permission)`; granularity and names: ADR-0039 ([api.md](api.md)); roles map to permissions per project (BFF: `Moderato:Bff:RolePermissions`; `JwtBearer` has no such mapping: policies check the `permission` claim, so the token must carry it, or add a claims transformation that applies the same role map). Resource-based in the handler: `IAuthorizationService.CanAsync` + a resource `AuthorizationHandler` ([api.md](api.md)); in a message or job `ICurrentUser.Principal` carries the user ID only, never permissions. IdP per project.
