# Moderato.EntityFrameworkCore.Idempotency

The durable `IIdempotencyStore` of a module, over its own DbContext on SQL Server: the idempotency record, the handler's changes and its outbox messages commit in one transaction, or none of them.

## Install
1. `<PackageReference Include="Moderato.EntityFrameworkCore.Idempotency" />` in `<M>.Infrastructure.Database` (or via `Moderato.Layer.Infrastructure.EfCore`).
2. DbContext: `modelBuilder.ApplyModeratoIdempotency()` in `OnModelCreating`, after `HasDefaultSchema("<module>")`. No `EnableRetryOnFailure` on this DbContext.
3. Module: `services.AddEntityFrameworkIdempotency<TDbContext>(Name)`; host: `services.AddModeratoIdempotency()` and `app.UseModeratoIdempotency()` ([Moderato.AspNetCore.Idempotency](Moderato.AspNetCore.Idempotency.md)).
4. Migration: the table below, from the module's migration: `Execute.Sql(IdempotencyTableScripts.CreateV2("banking"))` ([Moderato.Migrations](Moderato.Migrations.md)).

## Use
```csharp
// OrdersDbContext.OnModelCreating
modelBuilder.HasDefaultSchema("orders");
modelBuilder.ApplyModeratoOutbox();
modelBuilder.ApplyModeratoIdempotency();

// OrdersModule.Install: keyed by module name; MapModules() routes the module's endpoints to it
services.AddDbContext<OrdersDbContext>(options => options.UseSqlServer(connectionString));
services.AddEntityFrameworkIdempotency<OrdersDbContext>("orders");

// Endpoint: one SaveChanges joins the request's transaction; the store commits it with the record
app.MapPost("/orders",
        async ([FromBody] PlaceOrderRequest request, [FromServices] OrdersDbContext db, [FromServices] IOutbox outbox, CancellationToken cancellationToken) =>
        {
            db.Orders.Add(Order.Place(request.OrderId, request.Amount));   // the aggregate, mapped directly (ADR-0050)
            outbox.Publish(new OrderPlacedIntegrationEvent(request.OrderId, request.Amount), request.OrderId.ToString(CultureInfo.InvariantCulture));
            await db.SaveChangesAsync(cancellationToken);   // not visible to others, no relay nudge yet
            return TypedResults.Created($"/orders/{request.OrderId}", new { orderId = request.OrderId });   // stored, committed, nudged
        })
   .RequireIdempotencyKey();

// Retention job (e.g. hourly)
await db.DeleteExpiredIdempotencyRecordsAsync(time.GetUtcNow(), batchSize: 1000, cancellationToken);
```

|Type|Meaning|
|-|-|
|`ApplyModeratoIdempotency()`|`ModelBuilder` extension: maps the table into the default schema|
|`AddEntityFrameworkIdempotency<TDbContext>(module)`|Keyed scoped `IIdempotencyStore` over the scope's DbContext; once per module|
|`IdempotencyTables`|`TableName` the model maps (the DDL: `IdempotencyTableScripts` in `Moderato.Migrations`)|
|`DeleteExpiredIdempotencyRecordsAsync(now, batchSize, ct)`|`DbContext` extension for the retention job; returns the rows deleted|
|`EntityFrameworkIdempotencyOptions`|`LockTimeout`|

## Table `IdempotencyRecords` (schema = module)
|Column|Type|Null|Meaning|
|-|-|-|-|
|`Id`|`char(64)`|no|PK clustered: `IdempotencyKey.Id` (SHA-256 of tenant, user, endpoint, key)|
|`TenantId` · `UserId`|`uniqueidentifier` · `nvarchar(256)`|yes|Scope of the key (host scope, anonymous: `NULL`)|
|`Endpoint`|`nvarchar(450)`|no|Method + route pattern|
|`IdempotencyKey`|`nvarchar(255)`|no|The header value|
|`RequestHash`|`varchar(64)`|no|SHA-256 of method, path, query, body|
|`ExpiresAt`|`datetimeoffset`|no|First request + retention; index `IX_IdempotencyRecords_ExpiresAt`|
|`StatusCode` · `ResponseHeaders` · `ResponseBody`|`int` · `nvarchar(max)` (JSON object) · `varbinary(max)`|yes|The stored response; `NULL` only while pending (never committed)|

## Behaviour
|Step|What the store does|
|-|-|
|`BeginAsync`|Begins a read-committed transaction on the DbContext; `SET LOCK_TIMEOUT`; deletes the key's expired row; inserts the pending row; resets the lock timeout|
|Inserted|`Claimed`; the transaction stays open for the handler|
|Duplicate key (committed row)|Other hash `KeyReused`, else `Completed(response)`; rolled back|
|Lock timeout (another request's uncommitted claim)|`InFlight` (409); rolled back|
|Handler's `SaveChangesAsync`|Joins the transaction (aggregate, outbox, audit rows)|
|`CompleteAsync`|Writes status, headers, body to the pending row; commits; the outbox interceptor nudges the relay after the commit|
|`AbandonAsync`|Rolls back (pending row and business change); clears the change tracker|
|Crash, lost connection, scope disposed|The database rolls back: no row left, a retry claims anew|
|DbContext already in a transaction · retrying execution strategy|`InvalidOperationException` on `BeginAsync`|

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`EntityFrameworkIdempotencyOptions.LockTimeout`|1 s|Wait for another request's uncommitted claim before 409; 1 ms – 1 min (validated on start)|

## Rules
- Passes `IdempotencyStoreContract` and `TransactionalIdempotencyStoreContract` (`tests/Shared/IdempotencyContract`) on SQL Server.
- Handlers never commit or begin transactions themselves; one `SaveChangesAsync` per use case. Changes left unsaved are not saved by `CompleteAsync`.
- [Moderato.AspNetCore.Idempotency](Moderato.AspNetCore.Idempotency.md) · [Moderato.EntityFrameworkCore.Outbox](Moderato.EntityFrameworkCore.Outbox.md) · [ADR-0021](../../../../../../docs/adr/0021-backend-reliability.md)
- [Data access: SQL Server conventions](../../dotnet-backend/references/data-access.md)
