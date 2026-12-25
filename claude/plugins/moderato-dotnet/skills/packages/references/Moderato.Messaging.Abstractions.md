# Moderato.Messaging.Abstractions

For Application and repositories: what app code uses (outbox, event handlers, outcomes). No broker SDK, no runtime; the transport and store adapter ports and the registry live in [Moderato.Messaging](Moderato.Messaging.md) (ADR-0042).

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
public sealed class OrderRepository(
    [FromKeyedServices("orders")] IOutbox outbox,
    IDomainEventDispatcher dispatcher
)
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
        return MessageOutcome.From(new OrderErrors.NotFound(integrationEvent.OrderId));   // NotFoundError → Reject

    order.MarkPaid();
    var saved = await repository.SaveAsync(order, cancellationToken);

    return saved.Match(
        success: () => MessageOutcome.Handled,
        failure: MessageOutcome.From   // ConcurrencyError → Retry: reload and run again
    );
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
|`IDeadLetters`|Operator tooling (`IEnumerable<IDeadLetters>`, one per store/transport)|`ListAsync(take)` → `DeadLetterEntry(Id, Type, At, Error, Attempts, Source, TenantId)` without content; `GetContentAsync(id)` separately (guard it with its own permission); `ReplayAsync`/`DiscardAsync` → `bool`: true for the one caller that handled it. A replay keeps the message context, so it runs in the tenant of the message. Contract: `DeadLettersContract`|

## Rules
- [ADR-0019 Messaging abstraction](../../../../../../docs/adr/0019-backend-messaging-abstraction.md) · [ADR-0021 Reliability](../../../../../../docs/adr/0021-backend-reliability.md)
- [Architecture: events](../../dotnet-backend/references/architecture.md)
- Only integration events leave a module; a domain event handler never changes another aggregate.
- Handlers tolerate redelivery and out-of-order delivery (compare versions, upsert); never tokens in messages.
