# Moderato.Modules.Audit

The central audit module (ADR-0004), reusable as a package: subscribes to `<module>.audit-recorded.v1` of the modules you list, stores every record once in its own `audit` schema and serves `QUERY /api/moderato/audit/records`.

## Install
1. `<PackageReference Include="Moderato.Modules.Audit" />` in the host.
2. `builder.AddAuditModule(a => a.AuditedModules("banking", "payments").UseSqlServer(connectionString))`; `app.MapModules()` mounts it under `/api/moderato/audit` (a framework module, `IFrameworkModule`; `Moderato:Modules:audit:RoutePrefix` overrides).
3. Audited modules: `UseEntityFrameworkAuditing` ([Moderato.EntityFrameworkCore.Auditing](Moderato.EntityFrameworkCore.Auditing.md)); the host needs messaging (relay + transport), multi-tenancy, authentication and `AddPermissions`.
4. Migration: `.AddAudit()` in the app's Migrator ([Moderato.Modules.Audit.Migrations](Moderato.Modules.Audit.Migrations.md)).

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
|`AuditModule.ModuleName`|`audit`: schema, route group, inbox subscriptions `audit.<module>.audit-recorded.v1`|
|`AuditTables.Schema` · `RecordsTableName` (`Moderato.Modules.Audit.Infrastructure`)|`audit` · `AuditRecords` (the DDL is in `Moderato.Modules.Audit.Migrations`)|
|Request/response/permission|[Moderato.Modules.Audit.Contracts](Moderato.Modules.Audit.Contracts.md): `AuditRecordsQuery`, `AuditRecordItem`, `AuditPermissions.RecordsRead`|

## Table `audit.AuditRecords`
|Column|Type|Null|Meaning|
|-|-|-|-|
|`Sequence`|`bigint IDENTITY`|no|Clustered PK; tie-breaker of the sort|
|`RecordId`|`uniqueidentifier`|no|Unique (`UX_AuditRecords_RecordId`): stored once|
|`TenantId`|`uniqueidentifier`|yes|Tenant of the record; `NULL` = host work|
|`ScopeId` · `ParentScopeId`|`uniqueidentifier`|no · yes|Audit scope|
|`ScopeKey`|`nvarchar(200)`|no|Scope key (translated by the client)|
|`ScopeParameters` · `Changes`|`nvarchar(max)`|no|JSON: typed values · field changes|
|`TraceId`|`varchar(32)`|yes|W3C trace ID|
|`UserId`|`nvarchar(128)`|yes|`NULL` = system work|
|`Application`|`nvarchar(200)`|yes|The app itself or an API or MCP client ID; `NULL` = stored before this column|
|`Channel`|`varchar(32)`|yes|`web`, `api`, `mobile`, `mcp`; `NULL` = system work|
|`UnitId` · `ActingForUserId` · `SessionId`|`uniqueidentifier` · `nvarchar(128)` · `nvarchar(128)`|yes|Unit · user acted for · sign-in session (which keeps IP and device)|
|`Extensions`|`nvarchar(max)`|yes|JSON: the app's own data (`IAuditScope.Extend`); returned, not a filter|
|`OccurredAt`|`datetimeoffset`|no|When the change happened|
|`Module` · `EntityType`|`nvarchar(200)`|no|Publishing module · entity type key|
|`EntityId`|`nvarchar(200)`|no|Entity ID as text|
|`Action`|`varchar(16)`|no|`created`, `changed`, `deleted`, `read`|
|`EventKey`|`nvarchar(200)`|yes|Business event key|

Indexes, all led by `TenantId`: object (`Module, EntityType, EntityId, OccurredAt DESC, Sequence DESC`), user, time (`OccurredAt DESC, Sequence DESC`), scope, and filtered on `NOT NULL`: trace, unit, acting-for user, session.

## Behaviour
|Case|Result|
|-|-|
|Record delivered twice (relay retry, redelivery)|Stored once: inbox per message + `RecordId` check + unique index|
|Message from tenant scope, record of the same tenant|Stored with that tenant|
|Message from host scope (no tenant header)|Stored with the record's tenant (host maintenance writes tenant rows)|
|Record of another tenant than the message · module ≠ publisher · unreadable or too long|`Reject` (dead letter) with `audit.record-of-other-tenant` · `audit.record-of-other-module` · `audit.record-unreadable`|
|`QUERY /api/moderato/audit/records` in a tenant|That tenant's records only; all filters optional and combined (AND)|
|Same, in host scope|Untenanted records only|
|Sort|`OccurredAt` desc, then `Sequence` desc: stable across pages|
|Caller|Anonymous 401; without `audit.records.read` 403|

## Decisions
- **Not tenant-isolated** (`IsTenantOwned` not used): host-scope records have no tenant, and host maintenance stores a tenant's records without a tenant header. The store checks the tenant on write and filters it on read itself.
- **Layout: two packages, not the 8-project module layout.** A framework module ships as packages: `Modules.Audit.Contracts` is BCL-only so audited modules' infrastructure (and clients) can reference it; everything else (`AuditDbContext`, handler, endpoint) is internal to `Moderato.Modules.Audit`, with a namespace per layer (`Domain`, `Application`, `Infrastructure`, `Api`; ADR-0012). The module-layer analyzers (MOD05xx) do not apply to these assembly names.
- Own `DbContext`, own schema, own outbox/inbox: same rules as any module (ADR-0001).

## Rules
- [Audit](../../dotnet-backend/references/audit.md)
- [Multi-tenancy](../../dotnet-backend/references/multitenancy.md)
