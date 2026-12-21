# ADR-0057: Reusable modules: lockstep version, in the framework repo, extension model partly open

Proposed · framework · 2026-12-21

## Context
- #101: modules (Banking-style bounded contexts) reused across apps. Owner input 2026-12-17: versioning and location decided; extension model deliberately kept open.
- Real needs settled: options, replaceable services, events, extra fields, dynamic forms. UI slot overrides also wanted.

## Decision
- **Versioning**: a reusable module is versioned lockstep with the framework (ADR-0007). Own version only once a team splits off.
- **Location**: in the framework repo for now. A separate modules monorepo is possible later.
- **Extension model, settled** (owner, 2026-12-21):
  - One entry point: `AddXModule(options => ...)`. Options plus replaceable services (`Replace<I, T>`), events as extension points (ADR-0019).
  - **Entities by inheritance**: the app derives (`AppTenant : Tenant`) and registers it once with `options.UseEntity<AppTenant>()`. No generics. The module maps the derived type instead of the base (no TPH, no discriminator). Module constructors are `protected`; the module creates aggregates through a replaceable factory (`ITenantFactory`), which `UseEntity` sets. A convention test checks one derived type per extensible aggregate.
  - **DTOs by inheritance**: `AppTenantDto : TenantDto` with a replaceable mapper; the Zod schema extends the base (`.extend`).
  - **Storage**: the extra columns are real columns on the module's table, added by an app migration that only ALTERs (expand rule of ADR-0005). The app's migrations plug into the module's migration bundle and run right after the module's. A side table (`.UseExtensionTable(schema)`, entity splitting, same database only) is opt-in later.
  - **Tenancy per module**: option `Tenancy(Multi|Single)`. `TenantId` is a shadow property, never on the entity; column and query filter exist only in multi mode and only on tenant-owned entities. The schema has two shapes; a later switch needs a backfill migration. The convention test runs both modes.
  - **Dynamic forms**: fields and validation from a Zod schema (TanStack Form field definitions); position (screen, wizard step, group, order) from a separate layout schema. Extra fields show in the UI only through these two schemas, never automatically.
  - **One extension bundle per edge** (owner, 2026-12-21; edges of ADR-0044), each registered by its own options call, found by the host generator when referenced:
    - Core/domain (every host): `AppTenant`, factory, validators, event handlers; `AddTenantsModule(o => o.UseEntity<AppTenant>())`.
    - Web (web host only): `AppTenantDto`, mapper, endpoint changes; `MapTenantsModule(o => o.UseDto<AppTenantDto>(...))`. The DTO is not a core option.
    - Migrations (Migrator only, no DbContext): the app's ALTER scripts, found by assembly attribute like module migrations.
    - MCP and other edges: later; a new `IModuleWith<Edge>` package (ADR-0044) when the first case exists.
    - A coverage test checks that the hosts agree (a web host with the derived DTO has the derived entity in its core). Small apps may keep all bundles in one project with the same calls.
- **Wanted, not yet designed**: UI slot overrides.
- **Per-tenant custom fields**: not in v1; JSON column plus Zod schema, a later ADR.

## Open
- Spike: do the derived DTO and its fields reach OpenAPI and the generated Zod types without custom generator work?
- How the app's migrations plug into the module's bundle (version table, ordering, FluentMigrator class or embedded SQL); ADR-0005 amendment.
- Column-name clashes between the module's future columns and the app's (prefix or reserved names).
- Connection string per module and fallback (`ConnectionStrings:<Module>`, else `Default`) as module options.
- UI slot overrides: slot contract, how an app replaces one.
- Trigger and process for splitting a module to its own version or repo.
- Wizard-step layout and background checks (e.g. VAT verification via events and a job) as worked cases.

## Consequences
- No new packaging work now: modules stay in `src/` and follow ADR-0007.
- Each new module case is recorded on #101 to feed the open decisions; a follow-up ADR settles them.
