# Moderato.Modules.Audit

The central audit module (ADR-0004), reusable as a package: subscribes to `<module>.audit-recorded.v1` of the modules you list, stores every record once in its own `audit` schema and serves `QUERY /api/moderato/audit/records`, with a right per module and kind of record.

## Install
1. `<PackageReference Include="Moderato.Modules.Audit" />` in the host.
2. `builder.AddAuditModule(a => a.AuditedModules("banking", "payments").UseSqlServer(connectionString))`; `app.MapModules()` mounts it under `/api/moderato/audit` (a framework module, `IFrameworkModule`; `Moderato:Modules:audit:RoutePrefix` overrides).
3. Audited modules: `UseEntityFrameworkAuditing` ([Moderato.Auditing.EntityFrameworkCore](Moderato.Auditing.EntityFrameworkCore.md)); the host needs messaging (relay + transport), multi-tenancy, authentication and `AddPermissions`.
4. Migration: `.AddAudit()` in the app's Migrator ([Moderato.Modules.Audit.Migrations](Moderato.Modules.Audit.Migrations.md)).
5. Screen: npm package `@moderato-dev/module-audit` ([below](#screen)).

## Use
```csharp
// Host (src/dotnet/Modules/Audit/Moderato.Modules.Audit.Tests/Fixtures/AuditApp.cs)
builder.AddModule<NotesModule>();   // NotesModule: UseEntityFrameworkOutbox + UseEntityFrameworkAuditing
builder.AddAuditModule(audit => audit.AuditedModules(NotesModule.ModuleName).UseSqlServer(connectionString));
app.MapModules();

// The app's Migrator (tests: the fixture's MigrateAsync)
AuditMigrations.MigrateUp(connectionString);
```

```http
QUERY /api/moderato/audit/records
Content-Type: application/json

{ "module": "notes", "entityType": "note", "entityId": "42", "page": 1, "pageSize": 50 }
```

|API|Meaning|
|-|-|
|`AddAuditModule(this IHostApplicationBuilder, Action<AuditModuleBuilder>)`|Validates, registers `AuditModule` (`IModule` named `audit`)|
|`AuditModuleBuilder.AuditedModules(params IEnumerable<string>)`|Modules to subscribe to; not `audit`, no duplicates; none (a host without modules yet) = audits nothing|
|`AuditModuleBuilder.UseSqlServer(connectionString, sqlServer?)`|The audit module's database (one of these two is required)|
|`AuditModuleBuilder.UseSqlServerConnectionString(name, sqlServer?, fallbackName?)`|Same, the connection string `name` (else `fallbackName`, by convention `"Default"`, as every module) read from `IConfiguration` when the DbContext is first built: the host builds without it (OpenAPI at build); missing at use → `InvalidOperationException` naming it|
|`AuditModuleBuilder.WithPlatformSecurityEvents()`|Adds `QUERY /api/moderato/audit/security-events/platform`: security events of every tenant and of none (permission `identity.audit.read-platform-security`, users without a tenant only: else 403 `tenancy.platform-user-required`). Off by default|
|`AuditModuleBuilder.WithOwnSecurityEvents()`|Adds `QUERY /api/moderato/audit/security-events/own`: any signed-in user, only events about the own account. Off by default|
|`AuditModule.ModuleName`|`audit`: schema, route group, inbox subscriptions `audit.<module>.audit-recorded.v1`|
|`AuditTables.Schema` · `RecordsTableName` (`Moderato.Modules.Audit.Infrastructure.Database`)|`audit` · `AuditRecords` (the DDL is in `Moderato.Modules.Audit.Migrations`)|
|Request/response/permission|[Moderato.Modules.Audit.Contracts](Moderato.Modules.Audit.Contracts.md): `AuditRecordsQuery`, `AuditRecordItem`, `AuditPermissions`|

## Screen
`@moderato-dev/module-audit` (en, nl, fr, de): the audit log at `/audit`, for users with at least one audit right.

|Export|Use|
|-|-|
|`auditFeature`, `auditMessages`|`features` and `featureMessages` of the app. Filters in the URL; a row opens the action: changed fields, origin and all that followed from it|
|`auditTexts(import.meta.glob('../../*/*.Domain.Shared/locales/*.json', { import: 'default' }))`|`featureMessages`: the texts of the app's audit keys, from the locale files of its modules|
|`auditLogLink({ module, entityType, entityId })`|`<Link to={…}>` on a detail page: the log of that record. Takes every filter of the screen|
|`auditTraceUrl` in `config.json`|Optional link to the trace in your monitoring tool: `"https://<tool>/traces/{traceId}"`; without it no link|

Keys: the scope key (`audit.orders.placed`), `audit.entity.<entityType>`, `audit.field.<entityType>.<field>` (`audit.field.order.lines.quantity`), `<scope key>.<parameter>.<value>` for a parameter that is a code (`audit.security.sign-in-failed.reason.tenant-suspended`); without it the value shows as recorded. A value that can be absent: also `<scope key>.short`, the sentence without it. An action without a fitting text reads "Action without a description"; `AuditKeysAreTranslated` ([Moderato.Testing.Architecture](Moderato.Testing.Architecture.md)) fails first. The texts of the framework's own events (security, files, roles and users, tenants) are in the package, their record types and fields too; put `auditTexts(…)` before `auditMessages` to replace one.

## Table `audit.AuditRecords`
|Column|Type|Null|Meaning|
|-|-|-|-|
|`Sequence`|`bigint IDENTITY`|no|Clustered PK with `OccurredAt`; tie-breaker of the sort|
|`RecordId`|`uniqueidentifier`|no|Unique with `OccurredAt` (`UX_AuditRecords_RecordId`): stored once|
|`TenantId`|`uniqueidentifier`|yes|Tenant of the record; `NULL` = host work|
|`ScopeId` · `ParentScopeId`|`uniqueidentifier`|no · yes|Audit scope|
|`ScopeKey`|`nvarchar(200)`|no|Scope key (translated by the client)|
|`Category`|`varchar(16)`|no|`change`, `read`, `security`, `custom`|
|`ScopeParameters` · `Changes`|`nvarchar(max)`|no|JSON: typed values · field changes, those of child rows with their `row`|
|`TraceId`|`varchar(32)`|yes|W3C trace ID|
|`UserId`|`nvarchar(128)`|yes|`NULL` = system work or nobody|
|`SystemActor` · `TriggeredByUserId`|`nvarchar(128)`|yes|What did it without a user (`system:job:…`, `integration:github`) · the user who started it|
|`Application`|`nvarchar(200)`|yes|The app itself or an API or MCP client ID; `NULL` = stored before this column|
|`Channel`|`varchar(32)`|yes|`web`, `api`, `mobile`, `mcp`; `NULL` = system work|
|`UnitId` · `ActingForUserId` · `SessionId`|`uniqueidentifier` · `nvarchar(128)` · `nvarchar(128)`|yes|Unit · user acted for · sign-in session (which keeps IP and device)|
|`Extensions`|`nvarchar(max)`|yes|JSON: the app's own data (`IAuditScope.Extend`); returned, not a filter|
|`OccurredAt`|`datetimeoffset`|no|When the change happened; decides the period|
|`Module`|`nvarchar(200)`|no|Publishing module|
|`EntityType` · `EntityId`|`nvarchar(200)`|yes|Entity type key · entity ID as text; `NULL` = not about one entity. A security event: `user` + the user ID|
|`Action`|`varchar(16)`|no|`created`, `changed`, `deleted`, `read`, `recorded`|
|`EventKey`|`nvarchar(200)`|yes|Business event key|

Indexes, all led by `TenantId`: object (`Module, EntityType, EntityId, OccurredAt, Sequence`), user, time (`OccurredAt, Sequence`), scope, and filtered on `NOT NULL`: parent scope, trace, unit, acting-for user, session, system actor, triggered-by user. For the security event views, filtered on `Category = 'security'`: time, account (`EntityId`).

### Periods
- One period per month (UTC): partition function and scheme `AuditRecordsPerMonth`, for the table and its indexes. Everything stays in the database and searchable.
- The next 12 months exist ahead of time: the migration makes them, then the running app every 6 hours (procedure `audit.AddAuditPeriods`; several instances take turns). Is a month missing: its records are stored in the last period, writing never stops; the log warns.
- A search with `occurredFrom` and `occurredBefore` reads only those months. Without a time range it counts all records of the tenant: give screens and exports a range.

### Append-only
- The database refuses `UPDATE` and `DELETE` on the records for every identity (`DENY … TO public`), also one with `db_datawriter`. Nothing to configure per app.
- It does not bind `dbo`, `sysadmin` or the owner of the table: run the app with data rights only (`db_datareader` + `db_datawriter`), never as `db_owner` or `sa`; the Migrator has its own identity ([Moderato.Migrations](Moderato.Migrations.md#connection-strings)). Locally with `sa` it is not enforced.

## Behaviour
|Case|Result|
|-|-|
|Record delivered twice (relay retry, redelivery)|Stored once: inbox per message + `RecordId` check + unique index|
|Message from tenant scope, record of the same tenant|Stored with that tenant|
|Message from host scope (no tenant header)|Stored with the record's tenant (host maintenance writes tenant rows)|
|Record of another tenant than the message · module ≠ publisher · unreadable or too long|`Reject` (dead letter) with `audit.record-of-other-tenant` · `audit.record-of-other-module` · `audit.record-unreadable`|
|`QUERY /api/moderato/audit/records` in a tenant|That tenant's records only; all filters optional and combined (AND)|
|Same, in host scope|Untenanted records only|
|`GET /api/moderato/audit/scopes/{scopeId}/tree`|All that followed from the action `scopeId` belongs to: from its highest scope down, oldest first, at most 200 scopes and 500 records (`isTruncated`; `scopeId` itself and the scopes above it come first). Same rights and tenant as the search; what followed from a hidden record stays. A scope without any record cuts the tree there|
|Sort|`OccurredAt` desc, then `Sequence` desc: stable across pages|
|Caller|Anonymous 401; without any audit right 403|
|Right on units only (`IUnitAccess`, an app with `AddUnitTree`)|The records of those units and the units below them. Records without a unit need the right for the whole tenant. Per permission: another module can have other units|
|Names|`userName`, `unitName` … are looked up when read: units from the unit tree, users from `IUserNames` ([Moderato.Context](Moderato.Context.md)). Unknown: only the ID|
|`GET …/audit/access`|Any signed-in user: the modules the caller may see (none: empty), whether there are units and user names to filter on|
|`GET …/audit/units` · `…/audit/users` (`?search=`)|At most 20 choices for a filter, by name or ID: only units of the caller; users only with a right for the whole tenant|
|Rights, declared per audited module (kebab-case)|`<module>.audit.read-changes`: categories `change` and `custom` · `<module>.audit.read-views`: `read` · `identity.audit.read-security`: `security`, of the caller's tenant. Records without the right are left out, not refused|
|Security event views (`platform`, `own`)|404 until the host adds them. `own` ignores what the query asks for about someone else: empty|

## Decisions
- **Not tenant-isolated** (`IsTenantOwned` not used): host-scope records have no tenant, and host maintenance stores a tenant's records without a tenant header. The store checks the tenant on write and filters it on read itself.
- **Layout: two packages, not the 8-project module layout.** A framework module ships as packages: `Modules.Audit.Contracts` is BCL-only for hosts and clients; audited modules reference neither (MOD0502), only `Moderato.Auditing`; everything else (`AuditDbContext`, handler, endpoint) is internal to `Moderato.Modules.Audit`, with a namespace per layer (`Domain`, `Application`, `Infrastructure`, `Api`; ADR-0012). The module-layer analyzers (MOD05xx) do not apply to these assembly names.
- Own `DbContext`, own schema, own outbox/inbox: same rules as any module (ADR-0001).

## Rules
- [Audit](../../dotnet-backend/references/audit.md)
- [Multi-tenancy](../../dotnet-backend/references/multitenancy.md)
