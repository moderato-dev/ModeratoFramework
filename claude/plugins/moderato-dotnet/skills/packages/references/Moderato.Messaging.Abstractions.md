# Moderato.Messaging.Abstractions

The messaging ports: what application code uses (outbox, event handlers, outcomes) and what transport and store adapters implement. No broker SDK, no runtime; see `Moderato.Messaging` for registration and the relay.

## Install
1. `<PackageReference Include="Moderato.Messaging.Abstractions" />` (or via `Moderato.Layer.Application`)
2. Nothing to register here: `services.AddMessaging(...)` (`Moderato.Messaging`) wires the handlers.

## Use
```csharp
// <M>.Application: domain event → integration event, inside the transaction that raised it
public sealed class PublishOrderPaid : IDomainEventHandler<OrderPaid>
{
    public ValueTask HandleAsync(OrderPaid domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        outbox.Publish(new OrderPaidIntegrationEvent(domainEvent.OrderId, domainEvent.Amount), domainEvent.OrderId.ToString(CultureInfo.InvariantCulture));
        return ValueTask.CompletedTask;
    }
}

// <M>.Infrastructure.Database: dispatch before the one SaveChanges (aggregate + outbox rows commit together)
public sealed class OrderRepository([FromKeyedServices("orders")] IOutbox outbox, IDomainEventDispatcher dispatcher)
{
    public async Task SaveAsync(Order order, CancellationToken cancellationToken)
    {
        await dispatcher.DispatchAsync(order.DequeueEvents(), outbox, cancellationToken);
        // await db.SaveChangesAsync(cancellationToken);
    }
}

// Consuming module's Application: the outcome is explicit and cannot be ignored (MOD0101)
public async Task<MessageOutcome> HandleAsync(PaymentSucceededIntegrationEvent integrationEvent, MessageContext context, CancellationToken cancellationToken)
{
    var order = await repository.GetAsync(integrationEvent.OrderId, cancellationToken);
    if (order is null)
        return MessageOutcome.From(new OrderNotFoundError(integrationEvent.OrderId));   // NotFoundError → Reject
    order.MarkPaid();
    var saved = await repository.SaveAsync(order, cancellationToken);
    return saved.Match(() => MessageOutcome.Handled, MessageOutcome.From);   // ConcurrencyError → Retry: reload and run again
}
```

## Handler outcome
|Handler returns / does|Pump does|Ends as|
|-|-|-|
|`MessageOutcome.Handled`|Records the inbox row|Done; a redelivery is a `Duplicate`|
|`MessageOutcome.From(error)`|By error kind: `ConcurrencyError` as `Retry` (`StaleVersionError` as `Reject`), every other kind as `Reject`; no kind: `ArgumentException`|As below|
|`MessageOutcome.Retry(error)` (e.g. `ConcurrencyConflictError`)|Runs again in a fresh scope (reload), up to `MaxHandlerAttempts`|Then an exception: redelivered with backoff|
|`MessageOutcome.Reject(error)`|No inbox row, no retry|Dead letter, reason `<code>: <error>`|
|Throws|Scope disposed, no inbox row|Redelivered with backoff, dead letter after `MaxAttempts`|
|`default(MessageOutcome)`|`InvalidOperationException`|As a throw|

## Ports
|Type|Who|Contract|
|-|-|-|
|`IOutbox`|App (keyed by module)|`Publish<TEvent>(event, partitionKey)`; extension without key. Stages only; the caller commits|
|`IDomainEventHandler<TEvent>`|App|`ValueTask HandleAsync(event, IOutbox, ct)`; only publishes or adds audit meaning|
|`IDomainEventDispatcher`|Repository|`DispatchAsync(IReadOnlyList<IDomainEvent>, IOutbox, ct)`: in order, exact type, registration order|
|`IIntegrationEventHandler<TEvent>`|App|`Task<MessageOutcome> HandleAsync(event, MessageContext, ct)`|
|`MessageContext`|App|`MessageId`, `Type`, `Source`, `OccurredAt`, `DeliveryCount` (1 = first)|
|`MessageEnvelope`|Adapters|`MessageId` (v7), `Type`, `Source`, `OccurredAt`, `Body` (UTF-8 JSON), `Headers`, `PartitionKey?`|
|`IMessageTransport`|Transport adapter|`Task<IReadOnlyList<SendFailure>> SendAsync(batch, ct)`: returns the unsent; throw = whole batch failed|
|`SendFailure`|Transport adapter|`(MessageId, Error, IsPermanent)`; permanent = dead-letter now|
|`IMessagePump`|Called by transport adapters|`Task<DeliveryResult> DeliverAsync(subscription, envelope, deliveryCount, ct)`; throw = retry|
|`DeliveryResult`|Transport adapter|`Status`: `Handled`, `Duplicate` (complete) · `NoHandler`, `Rejected` (dead-letter with `Reason`)|
|`IOutboxStore`|Store adapter, keyed by module|`Append` · `LeaseBatchAsync(max, lease)` → `OutboxMessage(Envelope, FailedAttempts)` · `MarkSentAsync` · `MarkFailedAsync(id, lastError, retryAt?)` (null = dead letter) · `GetBacklogAsync` → `OutboxBacklog(PendingCount, DeadLetteredCount, OldestPendingAt?)`|
|`IInboxStore`|Store adapter, keyed scoped by module|`TryBeginAsync(subscription, id)` (false = duplicate) · `CompleteAsync` (persists if the handler's save did not)|
|`IOutboxSignal`|Store adapter|`Notify()` after a commit that appended: the relay runs now instead of at the next poll|
|`IMessagingRegistry`|Transports, AsyncAPI, convention tests|`Modules`, `Publications`, `Subscriptions`, `DomainEventHandlers`, `SubscriptionsFor(type)`|

## Adapter contract tests
Shared source in `tests/Shared/MessagingContract/` (namespace `Moderato.Messaging.Contract`). Link it into the adapter's test project:

```xml
<Compile Include="../Shared/MessagingContract/**/*.cs" LinkBase="Contract" />
<Using Include="Xunit" />
```

|Derive from|Implement|Proves|
|-|-|-|
|`MessageTransportContract`|`StartHostAsync(configureModules, ct)` (host with your transport, relay off), `UseStores(m)`; brokers: `DeliveryTimeout`, `AssertDeadLetteredAsync`|Routing by type, every subscriber, redelivery handled once, partition order, transient retry, dead letters, user and trace restored|
|`OutboxStoreContract`|`CreateFixtureAsync(FakeTimeProvider)` → `IOutboxStoreFixture` (`OpenStore()` per unit of work, `CommitAsync`)|Order, batch size, leases and takeover, no double lease under concurrency, retry time, attempts, dead letter, sent stays sent, all fields stored, backlog|
|`InboxStoreContract`|`CreateFixtureAsync()` → `IInboxStoreFixture` (`OpenStore()`)|New vs duplicate, abandoned begin forgotten, per subscription and message|

## Rules
- [ADR-0019 Messaging abstraction](../../../../../../docs/adr/0019-backend-messaging-abstraction.md) · [ADR-0021 Reliability](../../../../../../docs/adr/0021-backend-reliability.md)
- [Architecture: events](../../dotnet-backend/references/architecture.md)
- Only integration events leave a module; a domain event handler never changes another aggregate.
- Handlers tolerate redelivery and out-of-order delivery (compare versions, upsert); never tokens in messages.
