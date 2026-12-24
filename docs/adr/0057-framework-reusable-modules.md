# ADR-0057: Reusable modules: lockstep version, in the framework repo, extension by inheritance

Accepted · framework · 2026-12-21

## Context
- #101: modules (Banking-style bounded contexts) reused across apps. Owner input 2026-12-17: versioning and location decided; extension model deliberately kept open.
- Real needs settled: options, replaceable services, events, extra fields, dynamic forms. UI slot overrides also wanted.

## Decision
- **Versioning**: a reusable module is versioned lockstep with the framework (ADR-0007). Own version only once a team splits off.
- **Location**: in the framework repo for now. A separate modules monorepo is possible later. Splitting a module out (own version or repo) is parked (owner): stay a monorepo as long as possible; revisit at go-public.
- **Licensing** (owner, 2026-12-16): decided per module, apart from the framework's own licence (ADR-0013); a new reusable module states its licence when it is added.
- **As a microservice**: not specific to reusable modules; the module's edges move to their own host and keep the public paths (ADR-0044, ADR-0028).
- **Micro frontends**: later, on the shareable binding module; no federation dependency until an app needs it (ADR-0040).
- **Extension model, settled** (owner, 2026-12-21):
  - One entry point: `AddXModule(options => ...)`. Options plus replaceable services (`Replace<I, T>`), events as extension points (ADR-0019).
  - **Entities by inheritance**: the app derives (`AppTenant : Tenant`) and registers it once with `options.UseEntity<AppTenant>()`. No generics. The module maps the derived type instead of the base (no TPH, no discriminator). Module constructors are `protected`; the module creates aggregates through a replaceable factory (`ITenantFactory`), which `UseEntity` sets. A convention test checks one derived type per extensible aggregate.
  - **DTOs by inheritance**: `AppTenantDto : TenantDto` with a replaceable mapper; the Zod schema extends the base (`.extend`).
  - **Storage**: the extra columns are real columns on the module's table, added by an app migration that only ALTERs (expand rule of ADR-0005). The app's migrations plug into the module's migration bundle, found by assembly attribute like the module's own, and share the module's version table (owner): one history per module, the module's first, the app's after. The table of an extensible aggregate is public contract: normal releases only add; a rename, split or drop is a breaking change, only in a major (`!`, upgrade guide, expand → contract). A new database must migrate up cleanly (CI test). Required app columns follow expand → contract (ADR-0005): add nullable or with a default (FluentMigrator existing-rows handling), backfill, NOT NULL in a later release. Column-name clashes are caught by the app's schema-vs-model test only. The module writes aggregates only through the mapped entity (convention test).
  - **Cross-module**: the derived type is for the client app's customisation. Only app-owned modules may read derived fields, through an interface the app defines. Reusable modules do not depend on them; tenant-level information of a module lives in that module's settings (settings module), e.g. a shipping address format is a shipping setting per tenant, not a tenant property. A capability interface for reusable consumers (multiple inheritance) is not built; revisit when a case appears. A side table (`.UseExtensionTable(schema)`, entity splitting, same database only) is opt-in later.
  - **Tenancy per module**: option `Tenancy(Multi|Single)`. `TenantId` is a shadow property, never on the entity; column and query filter exist only in multi mode and only on tenant-owned entities. The schema has two shapes; a later switch needs a backfill migration. The convention test runs both modes.
  - **Dynamic forms**: fields and validation from a Zod schema (TanStack Form field definitions); position (screen, wizard step, group, order) from a separate layout schema. Extra fields show in the UI only through these two schemas, never automatically.
  - **One extension bundle per edge** (owner, 2026-12-21; edges of ADR-0044), each registered by its own options call, found by the host generator when referenced:
    - Core/domain (every host): `AppTenant`, factory, validators, event handlers; `AddTenantsModule(o => o.UseEntity<AppTenant>())`.
    - Web (web host only): `AppTenantDto`, mapper, endpoint changes; `MapTenantsModule(o => o.UseDto<AppTenantDto>(...))`. The DTO is not a core option.
      Spike #382: the module's endpoint handlers are generic over the DTO (`Map<TDto>(...) where TDto : TenantDto`, returning `Ok<TDto>`); `UseDto<T>` closes the call, so OpenAPI and the generated TypeScript carry the derived DTO (the schema is named `AppTenantDto`). A handler declared with the base DTO leaves the document without the derived fields and loses them in lists. Zod is not generated (ADR-0053): the app writes the `.extend` by hand.
    - Migrations (Migrator only, no DbContext): the app's ALTER scripts, found by assembly attribute like module migrations.
    - MCP and other edges: later; a new `IModuleWith<Edge>` package (ADR-0044) when the first case exists.
    - A coverage test checks that the hosts agree (a web host with the derived DTO has the derived entity in its core). Small apps may keep all bundles in one project with the same calls.
- **Wanted, not yet designed**: UI slot overrides.
- **Per-tenant custom fields**: not in v1; JSON column plus Zod schema, a later ADR.

## Open
- Derived request bodies (create/update DTOs) through the generic endpoint convention: untested.
- Generated TypeScript no longer has `TenantDto` when an app derives it (`AppTenantDto` replaces it).
- ADR-0005 amendment: app extension migrations in the module's bundle and version table (ordering of ids, fresh-database run, FluentMigrator class or embedded SQL).
- Database per tenant (Azure SQL elastic pools and tenant catalog): not decided; own decision issue. Per module: `ConnectionStrings:<Module>`, else `Default` (as the Migrator today), as module options.
- UI slot overrides: slot contract, how an app replaces one.
- Wizard step for an app's extra fields: decided with the first wizard use case (owner).
- Worked case, VAT number on a tenant, by use case: format check synchronous in the validator; verification asynchronous (`TenantCreated`/`TenantUpdated` event → app handler enqueues a job → job calls the VAT service and writes `VatVerified` through a module service).

## Consequences
- No new packaging work now: modules stay in `src/` and follow ADR-0007.
- Each new module case is recorded on #101 to feed the open decisions; a follow-up ADR settles them.
