---
name: dotnet-backend
description: Applies Moderato conventions to .NET backend code - modules, aggregates, results and errors, handlers, minimal API endpoints, repositories, integrations, multitenancy, audit, caching, paging, concurrency. Use when writing, changing or reviewing C# in a Moderato solution.
paths:
  - "**/*.cs"
  - "**/*.csproj"
  - "**/*.props"
---

# Moderato backend

.NET 11, C# 15. Strict build via `Moderato.Sdk`. Standard ASP.NET Core; no mediator, no AutoMapper, no scanning.

## Rules
1. Modules use only each other's `Application.Contracts`; own schema and migrations.
2. One folder per use case in `Application` and `Api`; one class per file.
3. One business action changes one aggregate; aggregates are always valid.
4. Business operations return `Result` with a `union` of their errors; unexpected failures throw.
5. Repositories: fully materialized, never `IQueryable`, no lazy loading.
6. `CancellationToken` on and forwarded by every async method.
7. Every list paged (25 default, 100 max), stable default sort.
8. `TimeProvider`, `DateTimeOffset` (UTC), `DateOnly` for dates.
9. Explicit wiring: `IModule.Install` + extension methods.
10. Data annotations + `/// <example>` on every contract property.
11. Booleans `Is`/`Has`/`Can`; auto-properties, `field` for setter logic.

## References
|Need|File|
|-|-|
|Projects, wiring, events, jobs, lookups|[architecture.md](references/architecture.md)|
|Aggregates, value objects, guards, IDs|[domain-modelling.md](references/domain-modelling.md)|
|Result, errors, status codes, Problem Details|[results-and-errors.md](references/results-and-errors.md)|
|Endpoints, OpenAPI, QUERY, paging, ETag, PATCH, idempotency|[api.md](references/api.md)|
|Repositories, migrations, DB conventions, caching, seeding|[data-access.md](references/data-access.md)|
|External integrations, resilience, tokens|[integrations.md](references/integrations.md)|
|Multitenancy|[multitenancy.md](references/multitenancy.md)|
|Audit, personal data|[audit.md](references/audit.md)|
|Build, packages, dates, config, DI, health, limits, authz|[platform.md](references/platform.md)|
|Example: domain + errors + translations|[example-domain.md](references/example-domain.md)|
|Example: contracts, handler, endpoints, lookup|[example-application-api.md](references/example-application-api.md)|
|Example: repository, module wiring|[example-infrastructure.md](references/example-infrastructure.md)|
|Example: builder, unit and integration tests|[example-tests.md](references/example-tests.md)|
