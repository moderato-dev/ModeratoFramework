# Messaging (ADR-0019)

Integration events leave the module through its outbox; other modules (or the module itself) subscribe. Domain events never leave. Package docs: [Moderato.Messaging](../../packages/references/Moderato.Messaging.md), [Abstractions](../../packages/references/Moderato.Messaging.Abstractions.md), [Outbox](../../packages/references/Moderato.EntityFrameworkCore.Outbox.md). Contents: flow · contracts · publish · subscribe · register · audit · tests.

## Flow
`aggregate.Raise(domainEvent)` → repository `dispatcher.DispatchAsync(aggregate.DequeueEvents(), outbox, ct)` → `IDomainEventHandler<T>` calls `outbox.Publish(integrationEvent, partitionKey)` → one `SaveChanges` commits row + outbox row + audit records → relay → transport → subscribers (new scope, context restored, inbox, handler).

## Contracts (in `<M>.Application.Contracts`)
<!-- snippet: account-opened-integration-event -->
```csharp
// Banking.Application.Contracts/Accounts/AccountOpenedIntegrationEvent.cs
public sealed record AccountOpenedIntegrationEvent(
    AccountId AccountId,
    CustomerId CustomerId,
    DateTimeOffset OpenedAt,
    bool IsFirstAccount
) : IIntegrationEvent<AccountOpenedIntegrationEvent>
{
    public static string MessageType => "banking.account-opened.v1";
}
```
- Wire name on the contract: `static string MessageType` from `IIntegrationEvent<TSelf>`, `<module>.<kebab-name>.v<n>` (MOD0601 checks the shape, `Publishes<T>()` the module prefix on start). Publisher and subscribers never repeat it as a string.
- Body: IDs and facts only (typed IDs serialise as primitives); never tokens. The envelope carries tenant, trace, user ID, audit scope, culture. Permissions do not travel: a handler runs as system actor `system:handler:<subscription>` with full rights within the tenant, `ICurrentUser.UserId` is `null`, `TriggeredByUserId` is the user behind the message (ADR-0068). The use case checks the user's permission before it publishes; an ID the handler needs goes in the body.
- Breaking body change → new type (`AccountOpenedV2IntegrationEvent`, `.v2`); consumers of v1 keep working until removed. Never rename a published `MessageType`.

## Publish: domain event → integration event
<!-- snippet: publish-account-opened -->
```csharp
// Banking.Application/Accounts/EventHandlers/PublishAccountOpened.cs — in the aggregate's EventHandlers/; it only translates.
public sealed class PublishAccountOpened : IDomainEventHandler<AccountOpened>
{
    public ValueTask HandleAsync(AccountOpened domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        outbox.Publish(
            new AccountOpenedIntegrationEvent(
                domainEvent.AccountId,
                domainEvent.CustomerId,
                domainEvent.OpenedAt,
                domainEvent.IsFirstAccount),
            domainEvent.CustomerId.ToString());   // partition: one customer's events in order
        if (domainEvent.IsFirstAccount)
        {
            outbox.Publish(
                new WelcomeBonusDueIntegrationEvent(
                    domainEvent.AccountId,
                    domainEvent.OpenedAt.AddDays(AccountConstants.WelcomeBonusDelayInDays)),
                domainEvent.CustomerId.ToString());
        }

        return ValueTask.CompletedTask;
    }
}
```
A domain event handler only translates; it never changes another aggregate. A domain event type handled in two modules fails the start.

## Subscribe
<!-- snippet: record-account-opened -->
```csharp
// Banking.Application/Customers/EventHandlers/RecordAccountOpened.cs
public sealed class RecordAccountOpened(
    ICustomerRepository customers
) : IIntegrationEventHandler<AccountOpenedIntegrationEvent>
{
    public async Task<MessageOutcome> HandleAsync(
        AccountOpenedIntegrationEvent integrationEvent, MessageContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var customer = await customers.GetAsync(integrationEvent.CustomerId, cancellationToken);
        if (customer is null)
            // NotFoundError: rejected (dead letter)
            return MessageOutcome.From(new CustomerErrors.NotFound(integrationEvent.CustomerId));

        customer.RecordAccountOpened(new(integrationEvent.AccountId, integrationEvent.OpenedAt));
        var saved = await customers.SaveAsync(customer, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From   // ConcurrencyError: retried (reload, run again)
        );
    }
}
```
|Outcome|Meaning|
|-|-|
|`Handled`|Done; inbox row committed with the handler's save; a redelivery is `Duplicate`|
|`From(error)`|By error kind: `ConcurrencyError` → `Retry` (not `StaleVersionError`), every other kind → `Reject`; override single errors in a switch above `_ => MessageOutcome.From(error)`|
|`Retry(error)`|Retryable business outcome (`ConcurrencyConflictError`): run again in a fresh scope, max 3, then an exception|
|`Reject(error)`|Permanent: dead letter at once with the reason|
|exception|Transient: redelivered with backoff, dead letter after `MaxAttempts`|

Never discard a `MessageOutcome` (MOD0101). Handlers tolerate repeats and out-of-order delivery: compare version or event time, upsert, ignore stale.

## Register (per module, in `Install`)
<!-- snippet: module-messaging -->
```csharp
// Banking.Module/BankingModule.cs
services.AddMessaging(Name, messaging => messaging
    .Publishes<AccountOpenedIntegrationEvent>()
    .Publishes<DailyBalanceSummaryIntegrationEvent>()
    .Publishes<WelcomeBonusDueIntegrationEvent>()
    .Handles<AccountOpened, PublishAccountOpened>()
    .On<AccountOpenedIntegrationEvent>().HandleWith<RecordAccountOpened>()
    // … a process manager: long-running-processes.md
    // a timeout: no subscriber class; args, due time, correlation; on a dedicated Due event because
    // AccountOpened already has its subscriber
    .On<WelcomeBonusDueIntegrationEvent>().ScheduleTimeout<PayWelcomeBonusJob, PayWelcomeBonusArgs>(
        e => new(e.AccountId), e => e.DueAt, e => e.AccountId)
    // module extension: UseEntityFrameworkOutbox<TDbContext>() + UseEntityFrameworkAuditing<TDbContext>(…)
    .UseBankingDatabase());
```
- `Publishes<TEvent>()` and `On<TEvent>().HandleWith<THandler>()` read the wire name from the contract; `THandler : IIntegrationEventHandler<TEvent>` is checked by the compiler. `On<T>()` without `HandleWith` fails at registration. No lambda handlers: the handler class translates the event into the use case, errors included.
- A timeout needs no handler class: `On<TEvent>().ScheduleTimeout<TJob, TArgs>(args, dueAt, correlation)` schedules the module's job ([jobs.md](jobs.md)); it is the module's one subscription to that event.
- A module may subscribe to its own integration events (`Publishes<T>()` and `On<T>()` for one type): the follow-up runs in its own transaction on another aggregate. Used when a use case would otherwise change two aggregates. More than one follow-up step: [long-running-processes.md](long-running-processes.md).
- The module name passed to `AddMessaging` matches `^[a-z][a-zA-Z0-9]*$` (no hyphen: it fails at start).
- One subscription per module per message type (`<module>.<type>`). Another module subscribes to the publisher's contract type with its own handler.
- Host: `builder.AddModeratoMessaging(m => m.UseInProcess())` (Development and Testing) or `m.UseAzureServiceBus()`, chosen in code by an environment branch (no `Host:*` key; snippet in [jobs.md](jobs.md#host-adapter-chosen-in-code)); the host references only the transport it chose (`--messaging azureservicebus`). Exactly one transport. A test on Service Bus replaces it in its fixture: `services.ReplaceModeratoMessagingTransport(m => m.UseAzureServiceBus())`.
- Outbox is a queue: sent rows are deleted, dead letters stay; order key = HiLo sequence. Inbox retention: a recurring job per module (`PurgeExpiredRecordsJob`: `DeleteInboxMessagesProcessedBeforeAsync`).
- Operators see dead letters through `IDeadLetters` and `IDeadJobs`, not SQL: the platform module lists them (no content; content has its own permission and is audited), replays them in the tenant of the message and discards them ([Moderato.Modules.Platform](../../packages/references/Moderato.Modules.Platform.md)). Replay and discard are `[OnlyInApp]`.

## Audit records travel the same way
`UseEntityFrameworkAuditing` publishes `<module>.audit-recorded.v1` (`AuditRecordedIntegrationEvent` in `Moderato.Auditing.Primitives`); the host's `AddAuditModule` subscribes. See [audit.md](audit.md).

## Tests
Convention tests over the app's registry (`factory.Services.GetRequiredService<IMessagingRegistry>()`, `Moderato.Testing.Architecture`): `MessagingConventions.EveryHandlerIsRegistered(registry, applicationAssemblies)` and `MessagingConventions.EverySubscribedEventIsPublished(registry, typeof(<EventPublishedOutsideTheApp>))`.
Flow tests run the relay and the handlers by hand: `await api.RelayAsync(ct)`; duplicate and reject paths through `IMessagePump.DeliverAsync("<module>.<messageType>", ...)` (the subscription name, not the module: a module name returns `NoHandler`) ([example-tests.md](example-tests.md)).
