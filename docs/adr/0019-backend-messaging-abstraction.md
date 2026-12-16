# ADR-0019: Messaging abstraction: own ports, outbox, explicit registration

Accepted · backend · 2026-12-10

Amendment decided 2026-12-16: `MessageType` on the contract, `.On<T>().HandleWith<THandler>()`, module edges/worker (#17, #18)

## Context
- Modules react to each other through integration events (ADR-0001); audit records travel the same way (ADR-0004).
- Today in-process (modular monolith); later Azure Service Bus when modules become services. Application code must not change then.
- `architecture.md` said "Outbox/messaging behind ports; tooling not chosen yet". This ADR chooses.
- No scanning, no mediator, minimal dependencies (ADR-0001, ADR-0006). Errors are never dropped silently (ADR-0002).

## Decision
- Own ports in `Moderato.Messaging.Abstractions`; runtime in `Moderato.Messaging`; one transport adapter per host (`Moderato.Messaging.InProcess` now, `.AzureServiceBus` later); stores per module (`Moderato.EntityFrameworkCore.Outbox`, in-memory for tests). Application code sees no broker SDK.

|Port|Used by|Purpose|
|-|-|-|
|`IOutbox` (keyed by module)|Domain event handlers, repositories|Stage an integration event in the caller's unit of work|
|`IDomainEventHandler<T>`, `IDomainEventDispatcher`|`<M>.Application`, repository|Translate domain → integration events before `SaveChanges`|
|`IIntegrationEventHandler<T>` → `MessageOutcome`|Consuming module|Handle a message in a new scope|
|`IMessageTransport`|Relay → adapter|Send a batch; report failures per message|
|`IMessagePump`|Adapter → runtime|Deliver one message to one subscription|
|`IOutboxStore`, `IInboxStore`, `IOutboxSignal`|Store adapters|Lease/mark outbox rows; dedupe deliveries; nudge the relay|
|`IMessagingRegistry`|Transports, AsyncAPI, convention tests|Enumerate publications, subscriptions, domain event handlers|

- Flow: `aggregate.Raise` → repository `DispatchAsync(DequeueEvents(), outbox)` before `SaveChanges` → handler `outbox.Publish(...)` → one `SaveChanges` commits aggregate + outbox rows → `OutboxRelay` leases → `IMessageTransport` → `IMessagePump` per subscription → new scope, context restored, inbox, handler.
- Only integration events enter the outbox; domain events never leave their module; a domain event handler never changes another aggregate (a domain event type handled in two modules fails on start).
- Registration, explicit per module in `IModule.Install`; typed closures, no reflection at dispatch:

```csharp
public sealed record OrderPaidIntegrationEvent(OrderId OrderId) : IIntegrationEvent<OrderPaidIntegrationEvent>
{
    public static string MessageType => "orders.order-paid.v1";   // the wire name is part of the contract
}

services.AddMessaging(Name, m => m
    .Publishes<OrderPaidIntegrationEvent>()
    .On<PaymentSucceededIntegrationEvent>().HandleWith<MarkOrderPaid>()   // THandler : IIntegrationEventHandler<PaymentSucceededIntegrationEvent>
    .Handles<OrderPaid, PublishOrderPaid>());
builder.AddModeratoMessaging(m => m.UseInProcess());   // exactly one transport
```

- Wire name on the contract (amendment, #17): `static abstract string MessageType` through `IIntegrationEvent<TSelf>`; the non-generic marker `IIntegrationEvent` stays for constraints, because an interface with a static abstract member cannot be a type argument (CS8920). Publisher and subscribers never repeat the name as a string; analyzer MOD0601 checks the shape at build time when the value is a constant, registration checks it again plus the module prefix.
- `.On<T>()` names the event, the next call names what reacts: `.HandleWith<THandler>()` (compiler-checked `THandler : IIntegrationEventHandler<T>`; `On<T>()` alone fails at registration). The handler class translates the event into the module's use case, errors included. No lambda form until a real case needs it. Later reactions attach to the same `On<T>()` (the timeout helper of ADR-0041).
- Framework message families whose wire name depends on the module (`<module>.audit-recorded.v1`, ADR-0004) register through `PublishesAs`/`SubscribesAs` (public, `[EditorBrowsable(Never)]`, documented as framework message families only).
- Convention tests (`Moderato.Testing.Architecture`, `MessagingConventions`) over the app's registry: every handler class is registered; every subscribed event has a publisher in the app, unless listed as published elsewhere (another service or system).

- Wire names: `<module>.<kebab-name>.v<n>`; a module publishes only names that start with its own name (global uniqueness without coordination); a breaking body change is a new version. Subscription = `<consuming module>.<message type>`, one per module and type.
- Envelope, CloudEvents-shaped: `MessageId` (Guid v7, the consumer's idempotency key), `Type`, `Source` (module), `OccurredAt`, `Body` (UTF-8 JSON), `Headers` (`IContextPropagator.Capture()`: trace, tenant, user ID, audit scope, culture; never tokens), `PartitionKey` (aggregate ID).
- Body: System.Text.Json web defaults; ID converters from every `IIdCatalog` registered in DI (the same catalogs ASP.NET Core and EF Core read).
- Handler outcome: integration handlers return `Task<MessageOutcome>` (`[MustUse]`): `Handled`, `Retry(error)` (retryable business outcome such as `ConcurrencyConflictError`: run again in a fresh scope, bounded), `Reject(error)` (permanent: dead letter with the error). Exceptions = transient (redelivered with backoff).
- Telemetry: activities `message.publish` (producer) and `message.consume` (consumer, child of publish) on `Moderato.Messaging`; meter `Moderato.Messaging` (published, failed, dead-lettered, backlog, oldest age, dead letters).
- Adapters prove themselves with shared contract tests (`tests/Shared/MessagingContract`: `MessageTransportContract`, `OutboxStoreContract`, `InboxStoreContract`).
- Amends `architecture.md` "Outbox and jobs": tooling chosen, see this ADR.

## Rejected
|Alternative|Why|
|-|-|
|MassTransit|Commercial licence from v9; large surface, own conventions and scanning; hides the outbox and retry choices we must explain|
|CAP (DotNetCore.CAP)|Outbox plus bus in one, but subscribers are discovered by attribute (`[CapSubscribe("name")]`: the magic string again) and scanning; no handler outcome, failures are exceptions and retries; its own dashboard and storage schema|
|Rebus|Free and small, but brings its own handler activation, retries (incl. second-level), outbox and transports: it would replace relay, pump and inbox rather than sit behind our ports; Rebus Fleet Manager is paid|
|Brighter (Paramore)|Command processor with its own outbox/inbox, pipeline attributes and message mappers per type; mediator style and optional assembly scanning; more surface than a modular monolith needs|
|Wolverine|Brings its own runtime, code generation and handler discovery; conflicts with explicit wiring and our Result pattern|
|NServiceBus|Paid; heavy for a modular monolith|
|Azure Service Bus SDK in application code|Locks modules to a broker, no in-process mode, no outbox transaction|
|MediatR / in-process mediator for events|Hides wiring (ADR-0001); no outbox, so events are lost on a crash|
|`Task` handlers with exceptions for everything|A business conflict or "never succeeds" would be either swallowed or retried blindly; an outcome type makes them explicit and the analyzer stops ignoring it|
|One shared outbox for all modules|Breaks when modules get their own databases; a module's outbox lives in its own DbContext|
|Reflection/assembly scanning for handlers|Opaque, slow start, unclear lifetimes (ADR-0001)|

## Consequences
- Own code to maintain (registry, relay, pump), kept small and covered by contract tests; adapters stay thin.
- Swapping in-process for Service Bus is a host change (`m.UseAzureServiceBus(...)`); the registry gives the adapter its topology.
- Repositories inject `[FromKeyedServices("<module>")] IOutbox`; handlers must be idempotent and tolerate out-of-order delivery.
- Reliability rules (transactions, retries, idempotency, ordering): ADR-0021.
