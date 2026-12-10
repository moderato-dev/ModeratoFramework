# Data access

## Repositories
- Interface in domain; implementation in `Infrastructure.Database`.
- No `IQueryable` out, no lazy loading, fully materialized (lists too).
- Write: whole aggregate; concurrency conflict at save → `ConcurrencyConflictError` (409).
- Read: specific queries (plain SQL allowed); frontend filters travel as data and are translated here.
- Storage model may differ from domain model.

## Migrations
- Per module; EF code-first vs FluentMigrator open (ADR-0005). Code-first → periodic migration zero.

## SQL Server conventions
- Schema camelCase per module; tables, columns PascalCase.
- IDs `int`/`long` identity; `Guid` v7 when needed.
- Real delete; audit keeps history; soft delete only on domain request.

## Caching
- HybridCache (memory; Redis as L2 when scaling).
- Invalidation mandatory: changing module publishes an event; handler removes tagged entries.

## Seed data
|Kind|Mechanism|
|-|-|
|Global reference data (countries, permissions)|Versioned migrations per module|
|Tenant defaults (roles, settings)|Tenant data migrations per module|
|Test data|Bogus, fixed seed, tests and local only|

Tenant data migrations: versioned, idempotent, applied version tracked per tenant; run on `TenantCreated` and on deploy for existing tenants; defaults may be updated but tenant-changed values are never overwritten; db-per-tenant first creates the DB and schema; provisioning has an audit scope and trace.
