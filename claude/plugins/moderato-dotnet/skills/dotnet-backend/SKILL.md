---
name: dotnet-backend
description: Applies Moderato conventions to .NET backend code - modules, aggregates, results and errors, handlers, minimal API endpoints, repositories, messaging, jobs, long-running processes, integrations, multitenancy, audit, caching, paging, concurrency. Use when writing, changing or reviewing C# in a Moderato solution.
paths:
  - "**/*.cs"
  - "**/*.csproj"
  - "**/*.props"
---

# Moderato backend

.NET 11, C# 15. Strict build via `Moderato.Sdk`. Standard ASP.NET Core; no mediator, no AutoMapper, no scanning. Examples: `tests/Banking` (every example is injected from its compiled code). New code: start from `dotnet new moderato-module` / `moderato-feature` (skills `new-module`, `new-feature`).

## Rules
1. Modules use only each other's `Application.Contracts`; own schema, migrations, DbContext, outbox.
2. One folder per aggregate, not per use case: `Events/` (Domain), `Errors/` (Domain.Shared), `EventHandlers/` + `Jobs/` (Application); mapping in `<Aggregate>Mappings.cs`; one class per file ([architecture.md](references/architecture.md#folders)).
3. One business action changes one aggregate; aggregates are always valid.
4. Business operations return `Result<T, TError>` / `Result<TError>`, `TError` a `union` of their errors; return the error itself (`return new OrderErrors.NotFound(id);`), pass one on with `return saved.Failure;`; never discard a result (MOD0101); unexpected failures throw. Errors bundled per aggregate: `OrderErrors.NotFound(id)`.
5. Repositories: whole aggregates, fully materialized, never `IQueryable`, no lazy loading; `public sealed`.
6. `CancellationToken` on and forwarded by every async method.
7. Every list paged (25 default, 100 max), stable default sort.
8. `TimeProvider`, `DateTimeOffset` (UTC), `DateOnly` for dates.
9. Explicit wiring: `IModule.Install` + extension methods. One `SaveChanges` per use case.
10. Handlers, subscribers and jobs are idempotent: delivery is at least once, maybe out of order.
11. Data annotations + `/// <example>` on every contract property.
12. Booleans `Is`/`Has`/`Can`/`Was`/`Had`; auto-properties, `field` for setter logic.
13. Null guards only at the edge (endpoints, message/job input, external clients); application and domain trust nullable reference types, no `ThrowIfNull` (MOD0505).
14. Code layout: blank lines between load · act · save; a guard's statement on its own line, then a blank line; primary constructor (record: from 4 parameters) and `Match` one argument per line, `)` on its own line; 120 columns (MOD0903); optional query filters with `WhereIf`, no `is { } x` tricks ([platform.md](references/platform.md#code-layout)).

## References
|Need|File|
|-|-|
|Projects, wiring, lookups|[architecture.md](references/architecture.md)|
|Aggregates, value objects, guards, IDs|[domain-modelling.md](references/domain-modelling.md)|
|Result, errors, status codes, Problem Details|[results-and-errors.md](references/results-and-errors.md)|
|Endpoints, host pipeline, OpenAPI, QUERY, paging, ETag, PATCH, idempotency|[api.md](references/api.md)|
|Repositories, DbContext, migrations, DB conventions, caching, seeding|[data-access.md](references/data-access.md)|
|Tools for AI clients (MCP)|[Moderato.AspNetCore.Mcp.md](../packages/references/Moderato.AspNetCore.Mcp.md)|
|Integration events, outbox, subscribers|[messaging.md](references/messaging.md)|
|Background jobs, recurring, adapters|[jobs.md](references/jobs.md)|
|Long-running processes: deadlines, process manager, which tool|[long-running-processes.md](references/long-running-processes.md)|
|Transactions, idempotency, retry, concurrency|[reliability.md](references/reliability.md)|
|External integrations, resilience, tokens|[integrations.md](references/integrations.md)|
|Files: upload, use in an action, download, cleanup|[files.md](references/files.md)|
|Mail: queue a mail, mail types, senders, failed mails · Notifications: types, routes, summary mails|[mail.md](references/mail.md) · [notifications.md](references/notifications.md)|
|Multitenancy|[multitenancy.md](references/multitenancy.md)|
|Units below the tenant (workspace, branch): own data per unit|[units.md](references/units.md)|
|Create, rename, archive units; the unit in the path|[units-lifecycle.md](references/units-lifecycle.md)|
|Roles per unit, lists over several units|[units-access.md](references/units-access.md)|
|Audit, personal data|[audit.md](references/audit.md)|
|Settings a platform or tenant admin changes at runtime|[settings.md](references/settings.md)|
|Passwords and keys an admin sets at runtime|[settings-secrets.md](references/settings-secrets.md)|
|Build, packages, code layout, dates, config, DI, health, limits, authz|[platform.md](references/platform.md)|
|Example: domain, errors, translations|[example-domain.md](references/example-domain.md)|
|Example: contracts, handler, endpoint, lookup|[example-application-api.md](references/example-application-api.md)|
|Example: GET with ETag, PUT with If-Match, PATCH|[example-http-versions.md](references/example-http-versions.md)|
|Example: repository, DbContext, registration, migration|[example-infrastructure.md](references/example-infrastructure.md)|
|Example: module wiring|[example-module.md](references/example-module.md)|
|Example: domain, integration and flow tests|[example-tests.md](references/example-tests.md)|
