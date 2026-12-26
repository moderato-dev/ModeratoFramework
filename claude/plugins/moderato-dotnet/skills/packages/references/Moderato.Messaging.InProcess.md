# Moderato.Messaging.InProcess

The in-process transport (modular monolith: the relay hands each message to the subscribing modules in this process) and in-memory outbox/inbox stores for tests. The first implementations of the messaging adapter contracts.

## Install
1. `<PackageReference Include="Moderato.Messaging.InProcess" />` in the host (and test projects).
2. Host: `builder.AddModeratoMessaging(m => m.UseInProcess())`.
3. Tests only: `services.AddMessaging("orders", m => m....UseInMemoryStores())`.

## Use
```csharp
// "No infrastructure" flow test: aggregate → domain event → outbox → relay → subscribers
builder.Services.AddMessaging("orders", m => m
    .Publishes<OrderPaidIntegrationEvent>()
    .Handles<OrderPaid, PublishOrderPaid>()
    .UseInMemoryStores());
builder.Services.AddMessaging("shipping", m => m.On<OrderPaidIntegrationEvent>().HandleWith<ShipOrder>().UseInMemoryStores());
builder.AddModeratoMessaging(m => m.UseInProcess().ConfigureRelay(options => options.IsEnabled = false));

await PayAsync(services, orderId: 1, amount: 25m);                                // repository dispatches, "commits"
await services.GetRequiredService<OutboxRelay>().RelayOnceAsync(cancellationToken); // deterministic delivery

var outbox = (InMemoryOutboxStore)services.GetRequiredKeyedService<IOutboxStore>("orders");
Assert.Equal(OutboxEntryState.Sent, Assert.Single(outbox.Entries).State);
```

|Type|Meaning|
|-|-|
|`UseInProcess()`|`ModeratoMessagingBuilder` extension: sets the in-process `IMessageTransport`|
|`UseInMemoryStores()`|`ModuleMessagingBuilder` extension: keyed singleton `InMemoryOutboxStore` (nudges the relay on append) and `InMemoryInboxStore`|
|`InMemoryOutboxStore`|`Entries`: snapshot of `InMemoryOutboxEntry(Envelope, State, FailedAttempts, LastError, RetryAt)`; `State` = `Pending`, `Sent`, `DeadLettered`|
|`IDeadLetters`|`UseInMemoryStores()` registers the store as the module's `IDeadLetters`: dead-lettered entries; replay makes them pending again|
|`InMemoryInboxStore`|`HasCompleted(subscription, messageId)`|

## Behaviour
|Case|Result|
|-|-|
|`SendAsync`|Each message to every subscription of its type via `IMessagePump`; send returns after delivery|
|Same `PartitionKey` in a batch|Delivered one after another in batch order; other keys concurrently|
|A subscriber throws|`SendFailure` (transient) for that message: the relay retries it with backoff; subscribers that handled it are skipped by their inbox|
|A subscriber rejects, or `NoHandler`|`SendFailure` (permanent): the outbox row is dead-lettered with `<subscription>: <reason>`; a throw elsewhere wins (retry first)|
|No subscribers|Sent (nobody listens)|
|`MessageContext.DeliveryCount`|Counted per message in this process; restarts at 1 after a restart|
|Ordering after a failure|A retried message can arrive after later messages of its key: handlers tolerate out-of-order delivery|

## Not durable
- In-memory stores keep nothing across restarts and are not transactional: `Append` is visible at once, `CompleteAsync` records at once.
- Never in production: there the module's EF Core outbox and inbox give the transaction and durability; the in-process transport is durable because the outbox is.

## Rules
- [Moderato.Messaging](Moderato.Messaging.md) · [ports and contract tests](Moderato.Messaging.Abstractions.md)
- [ADR-0019](../../../../../../docs/adr/0019-backend-messaging-abstraction.md) · [ADR-0021](../../../../../../docs/adr/0021-backend-reliability.md)
