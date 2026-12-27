# Moderato.EntityFrameworkCore.Outbox

The durable `IOutboxStore` and `IInboxStore` of a module, over its own DbContext on SQL Server: messages commit in the caller's `SaveChanges`, relays lease them safely side by side, inbox rows commit with the handler's save.

## Install
1. `<PackageReference Include="Moderato.EntityFrameworkCore.Outbox" />` in `<M>.Infrastructure.Database` (or via `Moderato.Layer.Infrastructure.EfCore`).
2. DbContext: `modelBuilder.ApplyModeratoOutbox()` in `OnModelCreating`, after `HasDefaultSchema("<module>")`.
3. Module: `services.AddMessaging(Name, m => m....UseEntityFrameworkOutbox<TDbContext>())` (or `services.AddEntityFrameworkOutbox<TDbContext>(Name)`). The DbContext is registered with `AddModuleDbContext`.
4. Tables: `FrameworkTables.Outbox` in the module's `ModuleMigrations.MigrateUp`, no migration in the module ([Moderato.Migrations](Moderato.Migrations.md)).

## Use
```csharp
// OrdersDbContext.OnModelCreating
modelBuilder.HasDefaultSchema("orders");
modelBuilder.ApplyModeratoOutbox();

// OrdersModule.Install
services.AddModuleDbContext<OrdersDbContext>(configuration, "orders");
services.AddMessaging("orders", m => m
    .Publishes<OrderPlacedIntegrationEvent>()
    .UseEntityFrameworkOutbox<OrdersDbContext>());

// Repository (one use case = one SaveChanges): aggregate + message commit together, or neither
db.Orders.Add(order);                           // the aggregate, mapped directly (ADR-0050)
outbox.Publish(new OrderPlacedIntegrationEvent(order.Id, order.Amount), order.Id.ToString(CultureInfo.InvariantCulture));
await db.SaveChangesAsync(cancellationToken);   // then the relay is nudged

// Consuming module: the handler's own save commits the effect and the inbox row
db.Shipments.Add(Shipment.Prepare(integrationEvent.OrderId, integrationEvent.Amount));
await db.SaveChangesAsync(cancellationToken);
return MessageOutcome.Handled;
```

|Type|Meaning|
|-|-|
|`ApplyModeratoOutbox()`|`ModelBuilder` extension: maps the tables and the sequence into the default schema|
|`UseEntityFrameworkOutbox<TDbContext>()` · `AddEntityFrameworkOutbox<TDbContext>(module)`|Keyed scoped `IOutboxStore`, `IInboxStore` and `IOutboxUnitOfWork` over the scope's DbContext; a save interceptor nudges the relay|
|`OutboxTables`|Table and sequence names the model maps (the DDL: `Moderato.Migrations`)|
|`DeleteInboxMessagesProcessedBeforeAsync(cutoff, batchSize, ct)`|`DbContext` extension; the clean-up calls it, a module does not have to|

## Tables (schema = module, e.g. `banking`)
`OutboxMessageSequence`: `bigint`, start 1, increment 100 (EF Core HiLo: append order assigned on `Append`, one round trip per 100 messages).

|`OutboxMessages`|Type|Null|Meaning|
|-|-|-|-|
|`Sequence`|`bigint`|no|PK clustered; append order (HiLo)|
|`MessageId`|`uniqueidentifier`|no|Unique index `IX_OutboxMessages_MessageId`|
|`Type` · `Source`|`nvarchar(200)` · `nvarchar(100)`|no|Wire name · publishing module|
|`OccurredAt`|`datetimeoffset`|no|Envelope time|
|`Body`|`varbinary(max)`|no|UTF-8 JSON|
|`Headers`|`nvarchar(max)`|no|JSON object (trace, tenant, user, audit scope, culture)|
|`PartitionKey`|`nvarchar(200)`|yes|Order key|
|`FailedAttempts`|`int`|no|Starts at 0|
|`LastError`|`nvarchar(2000)`|yes|Truncated|
|`RetryAt`|`datetimeoffset`|yes|Leasable from then (append time, then backoff); `NULL` = dead letter|
|`LeasedUntil`|`datetimeoffset`|yes|Lease end|

Index `IX_OutboxMessages_Pending` on (`OccurredAt`, `Sequence`) include (`RetryAt`, `LeasedUntil`) where `[RetryAt] IS NOT NULL`.

|`InboxMessages`|Type|Null|Meaning|
|-|-|-|-|
|`Subscription`|`nvarchar(300)`|no|PK nonclustered (`Subscription`, `MessageId`)|
|`MessageId`|`uniqueidentifier`|no||
|`ProcessedAt`|`datetimeoffset`|no|Clustered index `IX_InboxMessages_ProcessedAt` (retention deletes ranges)|

## Behaviour
|Case|Result|
|-|-|
|`Append`|Row added to the caller's DbContext; visible to relays only after the commit|
|Save fails|Neither the aggregate nor the message is stored; no nudge|
|Save that appended succeeds|`IOutboxSignal.Notify()`; inside the caller's transaction (an ambient `TransactionScope` too): after its commit, never after a rollback|
|`LeaseBatchAsync`|One `UPDATE ... OUTPUT` over a `TOP (n) ... WITH (UPDLOCK, READPAST, ROWLOCK)` CTE: oldest `OccurredAt`, then `Sequence`; skips sent, dead, not yet due, leased|
|Two relays|A row another relay is leasing is skipped, never handed out twice; lease expiry = takeover|
|`MarkSentAsync`|Deletes the rows (see retention); twice = no-op; a late `MarkFailedAsync` finds nothing: stays sent|
|`MarkFailedAsync(id, error, retryAt)`|`FailedAttempts + 1`, `LastError`, `RetryAt` (`null` = dead letter), lease released|
|`PostponeAsync(ids, until)`|`RetryAt = until`, lease released; no failed attempt|
|Time|Only from `TimeProvider` (never `SYSUTCDATETIME()`): relays and tests share one clock|
|`TryBeginAsync`|`false` when a committed row exists; else stages the row in the handler's DbContext|
|Handler saves|Inbox row commits with the effect; a concurrent duplicate fails that save on the PK, is redelivered and then is `Duplicate`|
|`CompleteAsync` after a handler that saved nothing|Inserts only the inbox row; other unsaved changes are not saved|

## Decisions
- Sent rows are deleted, not kept: the outbox is a queue; small tables keep the lease query cheap and need no cleanup job. History lives in the audit module, traces and the consumers' inboxes. Dead letters stay until replayed.
- Order key is a HiLo sequence, not `IDENTITY`: SQL Server does not guarantee identity order inside one multi-row insert, so two events of one aggregate saved together could swap.
- Inbox rows are deleted after 30 days on every host, without code in the module (`Moderato:ModuleTables:InboxRetention`, [Moderato.EntityFrameworkCore](Moderato.EntityFrameworkCore.md)); keep rows longer than a message can be redelivered (relay retries ≈ 2 h by default, dead-letter replays).

`AddEntityFrameworkOutbox` also registers the module's `IDeadLetters` (non-keyed, one per module): list, content, replay and discard through the port; a replay is one conditional `UPDATE` (handled once). `At` is `OccurredAt` (the table has no time of death). The SQL below does the same by hand.

## Operate
```sql
-- Dead letters of a module, then replay them (the relay picks them up at its next pass)
SELECT MessageId, Type, FailedAttempts, LastError FROM banking.OutboxMessages WHERE RetryAt IS NULL;
UPDATE banking.OutboxMessages SET RetryAt = SYSDATETIMEOFFSET(), FailedAttempts = 0 WHERE RetryAt IS NULL AND MessageId = @id;
```

## Rules
- [Moderato.Messaging](Moderato.Messaging.md) · [ports and contract tests](Moderato.Messaging.Abstractions.md): passes `OutboxStoreContract` and `InboxStoreContract` on SQL Server.
- [Data access: SQL Server conventions](../../dotnet-backend/references/data-access.md)
- [ADR-0019](../../../../../../docs/adr/0019-backend-messaging-abstraction.md) · [ADR-0021](../../../../../../docs/adr/0021-backend-reliability.md)
- SQL Server only; `AddDbContext` (scoped). The outbox rows carry no tenant filter: the relay runs in host scope.
