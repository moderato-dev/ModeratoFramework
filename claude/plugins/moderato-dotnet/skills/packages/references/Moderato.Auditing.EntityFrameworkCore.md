# Moderato.Auditing.EntityFrameworkCore

Audits a module's EF Core changes (ADR-0004): a `SaveChanges` interceptor diffs registered rows into `AuditRecord`s and adds them to the module's outbox in the same transaction, and stamps the "created/changed by and when" columns.

## Install
1. `<PackageReference Include="Moderato.Auditing.EntityFrameworkCore" />` in `<M>.Infrastructure.Database` (or via `Moderato.Layer.Infrastructure.EfCore`).
2. Aggregates and their owned child tables: `HasAuditColumns()`; module: `m.UseEntityFrameworkAuditing<TDbContext>(...)` next to `m.UseEntityFrameworkOutbox<TDbContext>()`; levels: `services.AddAuditPolicy(...)` (Moderato.Auditing).
3. Migration: the four audit columns on every audited table (below). `AddModeratoAuditing()` is called for you.

## Use
```csharp
// BankingDbContext.OnModelCreating: every aggregate table and owned child table gets the audit columns
modelBuilder.Entity<Customer>(customer =>
{
    customer.ToTable("Customers");
    customer.HasAuditColumns();   // CreatedAt, CreatedBy, ChangedAt, ChangedBy (shadow properties)
    customer.OwnsMany(c => c.Notes, note => { note.ToTable("CustomerNotes"); note.HasAuditColumns(); });
});

// BankingModule.Install: explicit type → entity type mapping, personal data outside the domain
services.AddAuditPolicy("banking", AuditLevel.Basic, banking => banking
    .Entity("customer", AuditLevel.Full, customer => customer.ExcludeValue("iban").Ignore("lastSeenAt"))
    .Entity("draft", AuditLevel.Off));
services.AddMessaging("banking", m => m
    .UseEntityFrameworkOutbox<BankingDbContext>()
    .UseEntityFrameworkAuditing<BankingDbContext>(audit => audit
        .Entity<Customer>("customer", customer => customer.Id)
        .Entity<Account>("account", account => account.Id)));

// Handler: the scope gives the records their business meaning; the repository's SaveChanges does the rest
using var action = scopes.Begin("audit.customers.registered", new Dictionary<string, AuditValue> { ["customerName"] = "Ada" });
```

|Type|Meaning|
|-|-|
|`UseEntityFrameworkAuditing<TDbContext>(audit)`|Publishes `<module>.audit-recorded.v1`, keyed scoped `IAuditRecordSink` and `IAuditRecorder` (key = module), interceptor on `TDbContext`|
|`AuditedEntitiesBuilder.Entity<TRow>(entityType, id, fields?)`|Exact row type → entity type key + ID (read after the insert); `fields.Field(nameof(Row.Prop), "key")` renames|
|`EntityFrameworkAuditing.AuditedTypes<TDbContext>(services)`|The types registered with `Entity<TRow>`, for the convention test `EveryAggregateHasAuditConfiguration`|
|`HasAuditColumns()`|On an entity or an owned child table (`OwnsMany`/`OwnsOne` with `ToTable`; not on `ToJson()`). Shadow columns, stamped on every insert/update of the row, whatever the level. `CreatedAt`, `CreatedBy`, `ChangedAt`, `ChangedBy` are reserved: a row property with one of these names fails at model build (use `StartedAt`)|
|`AuditColumns`|Column names (`EF.Property<DateTimeOffset>(row, AuditColumns.CreatedAt)` in queries)|
|`AuditRecordedIntegrationEvent`|The wire contract below, in [Moderato.Auditing.Primitives](Moderato.Auditing.Primitives.md)|
|`EntityFrameworkAuditing.UnscopedKey`|`audit.unscoped`: scope key of saves outside an audit scope (one new scope ID per save)|

## Audit columns (every audited table)
|Column|Type|Null|Stamped|
|-|-|-|-|
|`CreatedAt`|`datetimeoffset`|no|Insert; never changed afterwards (an overwrite is reverted)|
|`CreatedBy`|`nvarchar(128)`|yes|Insert; `ICurrentUser.UserId`, else its `SystemActor` (`system:job:…`); `NULL` = nobody|
|`ChangedAt`|`datetimeoffset`|no|Insert and every update|
|`ChangedBy`|`nvarchar(128)`|yes|Insert and every update|

## Behaviour
|Case|Result|
|-|-|
|Registered row added / changed / deleted|One record: `created` (non-null values) / `changed` (changed fields, old → new) / `deleted` (last non-null values)|
|Level `Off` · `Basic` · `Full`/`Reads`|Nothing · who/when/what, no fields · with field changes. Reads are not seen by EF: `.AuditedRead(...)` on the endpoint stores one fail-closed record per action ([audit](../../dotnet-backend/references/audit.md)); elsewhere `IAuditRecorder.RecordCurrentScopeAndSaveAsync(...)`|
|Field `ValueExcluded` · `Ignored`|Field name only, never a value · not recorded; a save changing only ignored fields records nothing|
|Never fields|Keys (they are the entity ID), the version (`HasVersion`, `rowversion`), computed columns, discriminator, audit columns, the tenant column of a tenant-owned row, `FormerSlugs` of a unit. Another concurrency token is a field (`slug`, `archivedAt` of a unit); a version without `HasVersion`: `Ignore("version")`|
|Values|Enums by name; converted values (strongly typed IDs) by stored value; field key = camelCase property name; an owned value (`OwnsOne`) is part of its owner's record: `<navigation><Property>` (`Buyer.Email` → `buyerEmail`), also when replaced by a new instance.|
|Child rows (`OwnsMany`, also rows of rows)|Part of the aggregate's record, never one of their own; a change in a row alone makes the aggregate `changed`. Field = `<collection>.<property>` (`lines.quantity`), `row` = the row's ID within the aggregate (`3`, a row of a row `3/1`) and what happened to it: `created`, `changed`, `deleted`. An added or removed row without a recorded value shows as the collection alone (`lines`). A new row with the key of a removed one is `changed`|
|Policy for child rows|As the aggregate; per field `ExcludeValue("lines.price")` or `Ignore("lines.price")`, all of them `ExcludeValue("lines")` or `Ignore("lines")`. Ignore a collection of many rows (the seats of a hall): every value is in the message|
|Category|That of the scope; a change saved in a `Read` scope is a `change`|
|Store-generated key (identity)|Record built after the insert in a second save, inside the caller's transaction (an ambient `TransactionScope` too) or one the interceptor begins and commits|
|Save fails (either save)|Nothing stored: neither the change nor its records|
|Another interceptor throws in `SavingChanges` (e.g. the tenant write guard registered after this one)|Nothing stored; the next save on that DbContext rolls back the transaction begun for it and forgets its records|
|Who, tenant, scope, time|`ICurrentUser`, the row's stamped tenant (tenant-owned rows; also in host maintenance) else `ITenantContext`, `IAuditContext.Current` (or `audit.unscoped`), `TimeProvider`; trace from the scope or `Activity.Current`|
|Origin|`ICurrentOrigin` of the scope; in a message or job that of the work that sent it. System work: `application` = the host's name, the rest `null`|
|DbContext not the scope's instance (factory, pool, `new`)|`InvalidOperationException` on save: the outbox writes to the scope's DbContext|

## Contract for the audit module
Consumed by [Moderato.Modules.Audit](Moderato.Modules.Audit.md) (`builder.AddAuditModule(a => a.AuditedModules("banking"))`).

- Message type `<module>.audit-recorded.v1` per audited module (`AuditRecordedIntegrationEvent.MessageTypeOf("banking")`); one message per record; partition key `<entityType>:<entityId>`, none without an entity; envelope headers carry user, tenant, trace and audit scope.
- The audit module subscribes once per audited module (`SubscribesAs`, hidden from IntelliSense and for framework message families only: the one module-dependent wire name; application events carry a static `MessageType`); store idempotently on `recordId` (at least once); `ToAuditRecord()` gives the `AuditRecord`.
- Body (System.Text.Json web defaults):

```json
{ "recordId": "guid", "scopeId": "guid", "parentScopeId": "guid|null", "scopeKey": "audit.customers.registered",
  "category": "change|read|security|custom",
  "scopeParameters": { "customerName": { "kind": "text", "value": "Ada" } },
  "traceId": "32 hex|null", "userId": "user-42|null", "systemActor": "system:job:…|null", "triggeredByUserId": "user-42|null", "tenantId": "0193f000-…|null",
  "application": "assistant", "channel": "web|api|mobile|mcp|null", "unitId": "guid|null", "actingForUserId": "user-7|null", "sessionId": "…|null", "occurredAt": "2026-12-10T09:00:00+00:00",
  "module": "banking", "entityType": "customer", "entityId": "17", "action": "created|changed|deleted|read|recorded", "eventKey": null,
  "changes": [ { "field": "name", "oldValue": null, "newValue": { "kind": "text", "value": "Ada" }, "isValueExcluded": false, "row": null },
               { "field": "iban", "oldValue": null, "newValue": null, "isValueExcluded": true, "row": null },
               { "field": "cards.limit", "oldValue": { "kind": "number", "value": "200.00" }, "newValue": { "kind": "number", "value": "250.00" },
                 "isValueExcluded": false, "row": { "id": "7", "action": "changed" } } ],
  "extensions": { "aiModel": { "kind": "text", "value": "large" } } }
```

|`kind`|`value` (invariant text)|
|-|-|
|`text` · `wholeNumber` · `number`|As is · `7` · `12.50`|
|`flag` · `identifier`|`true`/`false` · GUID `D`|
|`timestamp` · `date`|ISO 8601 `O` with offset · `yyyy-MM-dd`|

## Rules
- [Audit and personal data](../../dotnet-backend/references/audit.md) · [Moderato.Auditing](Moderato.Auditing.md) · [Moderato.EntityFrameworkCore.Outbox](Moderato.EntityFrameworkCore.Outbox.md)
- ADR-0004 (audit via module outbox), [ADR-0021](../../../../../../docs/adr/0021-backend-reliability.md) (one `SaveChanges` per use case)
- `AddDbContext`, not pooled: the interceptor reads the scope's user, tenant and outbox. With `EnableRetryOnFailure`, run a use case that inserts identity-keyed audited rows inside `CreateExecutionStrategy().ExecuteAsync(...)` with an explicit transaction.
