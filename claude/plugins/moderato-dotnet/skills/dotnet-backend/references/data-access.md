# Data access

## Demo data
A `seed` host command (`<Host>/Seeding/DemoData.cs`, after `migrate`) fills a local database. It lives in the host (modules do not know each other), calls the modules' own use cases in a tenant scope (never SQL), is idempotent per tenant, and relays the outbox at the end.

## Repositories
- Interface in `Domain` (`IAccountRepository`), implementation in `Infrastructure.Database`: `public sealed class AccountRepository(...)`, registered `AddScoped` in `Add<M>Database`.
- Whole aggregate in and out; no `IQueryable`, no lazy loading, fully materialized. Storage rows (`AccountRow`, `internal`) differ from the domain model: `ToDomain()` / `ApplyFrom(aggregate)`.
- `GetAsync` → `AsNoTracking` read; `SaveAsync(aggregate)` → `Task<Result<ConcurrencyConflictError>>`: load the tracked row, `ApplyFrom`, dispatch domain events (`IDomainEventDispatcher.DispatchAsync(aggregate.DequeueEvents(), outbox, ct)`), then `db.SaveAggregateAsync(row, aggregate, ct)` (checks the aggregate's version; conflict or deleted → `ConcurrencyConflictError`).
- Read side: specific read stores (ports in `Application`, e.g. `ICustomerAccountsReadStore`); plain SQL allowed; frontend filters travel as data and are translated here.
- Inject the module's outbox: `[FromKeyedServices(BankingNames.Module)] IOutbox outbox`.

## DbContext (`BankingDbContext`)
- `public sealed`, implements `ITenantIsolatedDbContext`; `ConfigureConventions` → `UseStronglyTypedIds(idCatalogs)`; `OnModelCreating`: `HasDefaultSchema`, `ApplyModeratoOutbox()`, `ApplyModeratoIdempotency()`, per row: `ToTable`, `HasMaxLength` from constants, `HasVersion(r => r.Version)`, `IsTenantOwned()`, `HasAuditColumns()`.
- Registration: `AddDbContext<…>(o => o.UseSqlServer(configuration.GetConnectionString(name) ?? throw …).UseTenantIsolation())`; no `EnableRetryOnFailure` (idempotency needs a user transaction). The connection string is read lazily (inside the options lambda): the build-time OpenAPI run starts `Program` without connection strings.
- Tables are created by migrations, never by EF Core.

## Versions
- Version = application-incremented `bigint` on the root row (not `rowversion`); ETag = version. Writes past `SaveAggregateAsync` (raw SQL, `ExecuteUpdate`) must set `Version = Version + 1`.

## Tenants
- `IsTenantOwned()` adds `TenantId varchar(63)`, a query filter and a save guard; fail-closed (a query on a tenant-owned row in host scope throws). Only `BypassForHostMaintenance(reason)` bypasses. Details: [multitenancy.md](multitenancy.md).

## Migrations (ADR-0005: FluentMigrator, per module)
- `<M>.Infrastructure.Database/Migrations/`: `<M>Migrations.MigrateUp(connectionString)` (own runner), `<M>VersionTable` (`<schema>.VersionInfo`, `OwnsSchema`), `Create<M>Tables` with `[Migration(yyyy_MM_dd_nnnn)]`.
- Framework tables: `Execute.Sql(OutboxTables.CreateScriptV1(Schema))`, `Execute.Sql(IdempotencyTables.CreateScriptV1(Schema))` in the module's first migration. Never edit an applied migration: add one. `Down` throws.
- Run by the host command `dotnet run --project src/<App>.Host -- migrate` (deploy step, identity with DDL rights) and by the integration-test fixture; **never at app start**. The host's `DatabaseMigrations.RunAsync` lists every module (`<M>Migrations.MigrateUp`), the audit module and Hangfire's schema.

## SQL Server conventions
- Schema camelCase per module; tables, columns PascalCase; tenant column first in every index.
- IDs `int`/`long` identity; `Guid` with `GuidKind.SqlServerSequential` when needed (a v7 Guid is out of insert order on SQL Server). Money `decimal(19,2)`.
- Real delete; audit keeps history; soft delete only on domain request.
- Audit columns (`CreatedAt/By`, `ChangedAt/By`) on every aggregate table.

## Caching
- HybridCache (memory; Redis as L2 when scaling). Invalidation mandatory: changing module publishes an event; handler removes tagged entries.

## Seed data
|Kind|Mechanism|
|-|-|
|Global reference data (countries, permissions)|Versioned migrations per module|
|Tenant defaults (roles, settings)|Tenant data migrations per module|
|Test data|Bogus, fixed seed, tests and local only|

Tenant data migrations: versioned, idempotent, applied version tracked per tenant; run on `TenantCreated` and on deploy for existing tenants; defaults may be updated but tenant-changed values are never overwritten; db-per-tenant first creates the DB and schema; provisioning has an audit scope and trace.
