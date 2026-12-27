# Data access

## Demo data
A `seed` host command (`<Host>/Seeding/DemoData.cs`, after the Migrator) fills a local database. It lives in the host (modules do not know each other), calls the modules' own use cases in a tenant scope (never SQL), is idempotent per tenant, and relays the outbox at the end. The Migrator never seeds: it is schema only, without app services.

## Repositories
- Interface in `Domain` (`IAccountRepository`), implementation in `Infrastructure.Database`: `public sealed class AccountRepository(...)`, registered `AddScoped` in `Add<M>Database`.
- A module with all its infrastructure in one project (every framework module): DbContext, tables, rows, repositories and stores sit in `Infrastructure/Database/`, namespace `<M>.Infrastructure.Database`. App modules have the separate `<M>.Infrastructure.Database` project instead.
- Whole aggregate in and out; no `IQueryable`, no lazy loading, fully materialized. EF Core maps the aggregate itself (ADR-0050): no row class, no `ToDomain`/`ApplyFrom`.
- `GetAsync` → tracked load (`db.Accounts.SingleOrDefaultAsync(...)`, owned children included); `SaveAsync(aggregate)` → `Task<Result<ConcurrencyConflictError>>`: dispatch domain events (`IDomainEventDispatcher.DispatchAsync(aggregate.DequeueEvents(), outbox, ct)`), then `db.SaveAggregateAsync(aggregate, ct)` (adds a new one; checks the loaded version; conflict or deleted → `ConcurrencyConflictError`). One `SaveAsync` per aggregate root; a save that stores more aggregates dispatches `db.DequeueEvents(aggregate)` ([reliability.md](reliability.md#transaction-boundary)).
- Unique value (code, number, name): the handler checks first (`FindByCodeAsync`), the unique index decides when two users save at once. Declare it in the DbContext (`HasIndex(TenantOwnership.TenantIdProperty, nameof(X.Code)).IsUnique().HasDatabaseName(<the migration's name>)`), register its error in the repository (`SaveErrors.OnUniqueIndex`) and return it: `AddAsync` → `Task<Result<XErrors.CodeTaken>>`, via `db.SaveAggregateAsync(x, AddErrors, ct)`. Without it the second user gets a 500 ([Concurrency](../../packages/references/Moderato.EntityFrameworkCore.Concurrency.md#unique-index--domain-error)).
- Children → owned child tables: the domain keeps `private readonly List<OrderLine> _lines` behind `IReadOnlyList<OrderLine> Lines`; `order.OwnsMany(o => o.Lines, line => { line.ToTable("OrderLines"); line.WithOwner().HasForeignKey("OrderId"); line.IsTenantOwned(); line.HasAuditColumns(); })`. A removed child is deleted; any child change raises the root's version.
- A new version of a whole list (a price list): never `_lines.Clear()` + `AddRange(...)`; the audit then shows every row deleted and created. Match on what identifies the row (zone + ticket type): remove what is gone, change the found instance, add what is new. The same instance = the same row. Exception: rows without a value of their own that the audit ignores (the seats of a hall).
- JSON only through EF Core (`OwnsMany(...).ToJson()`, `ComplexProperty(...).ToJson()`) for a value list never queried or constrained; never `JsonSerializer` into a string column (MOD0403).
- Domain shape EF Core needs: a private constructor it can bind (or a private parameterless one), `{ get; private set; }`, collections in a private `List<T>` field. Multi-field value (`AccountReference`) → `ComplexProperty` (columns on the owner's table, `HasColumnName`); hand-written value record → `HasConversion(v => v.Value, s => X.FromStorage(s))`.
- Opt-in separate persistence model (legacy table shape; say why in the repository's summary): `<Aggregate>Row`, `HasVersion(r => r.Version)`, `SaveAggregateAsync(row, aggregate, ct)`.
- Read side: specific read stores (ports in `Application`, e.g. `ICustomerAccountsReadStore`); plain SQL allowed; frontend filters travel as data and are translated here.
- A read store: `AsNoTracking()`, optional filters with `.WhereIf(query.X is not null, r => r.X == query.X)` (MOD0404), a stable order (`OrderBy(…).ThenBy(r => r.Id)`; the user's column: a `switch` on `query.Sort` with `.OrderBy(r => r.X, query.Direction)`), then `.ToPagedResultAsync(query, <Aggregate>Mappings.ToListItem, ct)` (one count, one page, projected in SQL; `Moderato.EntityFrameworkCore.Querying`); inline projection only for a computed row with one endpoint ([architecture.md](architecture.md#folders)). No hand-rolled `Skip`/`Take` (MOD0402).
- Inject the module's outbox: `[FromKeyedServices(BankingNames.Module)] IOutbox outbox`.

## DbContext (`BankingDbContext`)
- `public sealed`, implements `ITenantIsolatedDbContext`; `ConfigureConventions` → `UseStronglyTypedValues(idCatalogs)` and `Properties<string>().HaveMaxLength(StringLengths.Default)` (no string column is `nvarchar(max)` by accident); `OnModelCreating`: `HasDefaultSchema`, `ApplyModeratoOutbox()`, `ApplyModeratoIdempotency()`, then per entity `modelBuilder.ApplyConfiguration(new <Entity>EntityTypeConfiguration())` (one by one, no assembly scanning, ADR-0001); the mapping lives in `Configurations/<Entity>EntityTypeConfiguration.cs`, one `internal sealed class` per entity implementing `IEntityTypeConfiguration<T>` (only what needs the context stays in the DbContext: schema, conventions, filters on its own state). A configuration holds: `ToTable`, `HasMaxLength(StringLengths.Name)` or a module constant where the length is not the default (a deliberate `nvarchar(max)`: `HasColumnType("nvarchar(max)")`), an enum `HasConversion<string>().HasMaxLength(StringLengths.Code).IsUnicode(false)` (the default length only covers `string` properties), `HasVersion()`, `IsTenantOwned()`, `HasAuditColumns()`; per owned child table: `ToTable`, `IsTenantOwned()`, `HasAuditColumns()`.
- Registration: `services.AddModuleDbContext<…>(configuration, <M>Names.Module, options => options.UseTenantIsolation())`: SQL Server on `ConnectionStrings:<module>`, else `Default`; no `EnableRetryOnFailure` (idempotency needs a user transaction). The connection string is read at the first DbContext: the build-time OpenAPI run starts `Program` without connection strings.
- Every module checks it: `BoundingEvery<M>StringColumn` in the convention tests (generated), `SchemaAssert.EveryStringColumnHasALength<<M>DbContext>(host.Services)`.
- Tables are created by migrations, never by EF Core.
- A strongly typed value is one column (`UseStronglyTypedValues`); LINQ over its `.Value` does not translate: compare whole values (`c.Email == email`); search inside it with `((string)(object)c.Name).Contains(s)` (a `CAST`, not sargable). A `decimal` value object states its precision in `ConfigureConventions`: `configurationBuilder.Properties<Price>().HavePrecision(18, 2)`.

## Versions
- Version = application-incremented `bigint` on the root table (not `rowversion`); ETag = version. Writes past `SaveAggregateAsync` (raw SQL, `ExecuteUpdate`) must set `Version = Version + 1`.

## Tenants
- `IsTenantOwned()` adds `TenantId uniqueidentifier`, a query filter and a save guard; fail-closed (a query on a tenant-owned row in host scope throws). Only `BypassForHostMaintenance(reason)` bypasses. Details: [multitenancy.md](multitenancy.md).
- App with units (`ModeratoUnits`): every entity also says `IsOwnedBy<TUnit>()` or `IsSharedAcrossUnits()`. Details: [units.md](units.md).

## Migrations (ADR-0005: FluentMigrator, per module)
- Project `<M>.Database.Migrations` (`Moderato.Migrations`, sees `<M>.Domain.Shared`, never the DbContext): `<M>Migrations.MigrateUp(cs) => ModuleMigrations.MigrateUp(cs, <M>Names.Module, FrameworkTables.Outbox | FrameworkTables.Idempotency, typeof(<M>Migrations).Assembly)` (own history `<schema>.VersionInfo`, which creates the schema), marked `[assembly: ModuleMigrationsAssembly(typeof(<M>Migrations), <M>Names.Module)]` for the Migrator (convention `MigrationsAssemblyIsMarked`; unmarked, the module is silently not migrated), and the migrations in its `Migrations/` folder (marker class beside it), one class per file with `[Migration(yyyy_MM_dd_nnnn)]`, named after its version: `M_<yyyyMMdd>_<nnnn>_<Name>` (`M_20260301_0001_Create<M>Tables`), so the order shows in file and class names (convention `MigrationsAreNumbered`; the attribute stays the truth).
- Framework tables (outbox, inbox, idempotency): no migration in the module; `MigrateUp` names the ones the DbContext maps (`FrameworkTables`, `None` for neither) and creates and upgrades them in the module's schema, history `<schema>.ModeratoVersionInfo`. Expired keys and inbox rows after 30 days are deleted without code (`Moderato:ModuleTables`, [Moderato.EntityFrameworkCore](../../packages/references/Moderato.EntityFrameworkCore.md)). Never edit an applied migration: add one. `Down` throws.
- Expand → contract: a release only adds (tables, nullable or defaulted columns, indexes); drop or rename in a later release than the code that stops using the old shape. A new NOT NULL column gets a default.
- Run by the app's Migrator `src/<App>.Migrator` (`dotnet run --project src/<App>.Migrator`; deployed: a pipeline step or container job before the new version, identity with DDL rights) and by the integration-test fixture (`ModeratoMigrator.MigrateAsync(configuration, DatabaseMigrations.Configure, ct)`); **never at app start**, never from the host (`HostConventions.HostLoadsNoMigrations`). The Migrator is the framework's: `Main` = `ModeratoMigrator.RunAsync(args, DatabaseMigrations.Configure)`; `Configure` lists the steps: `.AddReferencedModules()` (generated, every module), `.AddAudit()`, `.AddHangfire()` (generated with Hangfire), `.AddBffSessions()`, `.AddIdentity(hasUsersPerTenant)` as the host needs them. No hand-written plumbing (signals, exit codes, database creation) in the app.
- Schema-vs-model test per DbContext: `SchemaAssert.MatchesModelAsync<<M>DbContext>(api.Services)` (`Moderato.Testing.Integration.EntityFrameworkCore`, generated by the module template; what it checks: its package doc).
- The Migrator logs what it applies, exits 1 on failure, stops between steps on Ctrl+C/SIGTERM; two runs at once take turns per module (application lock). In Development it creates a missing database first.
- Connection strings: `ConnectionStrings:<Module>`, else `ConnectionStrings:Default`; authentication in the connection string (`Password=` · `Integrated Security=true` · `Authentication=Active Directory Managed Identity`), from environment variables or Key Vault; the Migrator's identity needs DDL rights, the host's data rights only ([Moderato.Migrations](../../packages/references/Moderato.Migrations.md#connection-strings)).

<!-- snippet: schema-matches-model -->
```csharp
// Banking.IntegrationTests/MatchingTheSchemaToTheModel.cs — one test per DbContext, on the database the module's own migrations (MigrateUp) migrated.
[Trait("Category", "slow")]
public sealed class MatchingTheSchemaToTheModel(
    BankingApi api
) : IClassFixture<BankingApi>
{
    [Fact]
    public async Task The_migrated_schema_matches_the_BankingDbContext_model() =>
        await SchemaAssert.MatchesModelAsync<BankingDbContext>(api.Services);
}
```

## SQL Server conventions
- Schema camelCase per module; tables, columns PascalCase; tenant column first in every index.
- IDs `int`/`long` identity; `Guid` with `GuidKind.SqlServerSequential` when needed (a v7 Guid is out of insert order on SQL Server). Money `decimal(19,2)`.
- Real delete; audit keeps history; soft delete only on domain request.
- Audit columns (`CreatedAt/By`, `ChangedAt/By`) on every aggregate table and child table.

## Caching
- HybridCache (memory; Redis as L2 when scaling). Invalidation mandatory: changing module publishes an event; handler removes tagged entries.

## Seed data
|Kind|Mechanism|
|-|-|
|Global reference data (countries, permissions)|Versioned migrations per module|
|Tenant defaults (roles, settings)|Tenant data migrations per module|
|Test data|Bogus, fixed seed, tests and local only|

Tenant data migrations: versioned, idempotent, applied version tracked per tenant; run on `TenantCreated` and on deploy for existing tenants; defaults may be updated but tenant-changed values are never overwritten; db-per-tenant first creates the DB and schema; provisioning has an audit scope and trace.
