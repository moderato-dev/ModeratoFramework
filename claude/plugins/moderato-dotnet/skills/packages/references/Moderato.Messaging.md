# Moderato.Messaging

The messaging runtime: explicit registration per module, the outbox writer, the domain event dispatcher, the outbox relay (at least once, lease, backoff, dead letter) and the message pump (scope, context, inbox, handler outcome). Transport-neutral: one adapter per host.

## Install
1. `<PackageReference Include="Moderato.Messaging" />` in `<M>.Module` and the host (or via `Moderato.Layer.Host`).
2. Per module, in `IModule.Install`: `services.AddMessaging(Name, m => ...)`, plus the module's stores (EF Core outbox; `m.UseInMemoryStores()` in tests).
3. Host: `builder.AddModeratoMessaging(m => m.UseInProcess())`: exactly one transport. Calls `AddModeratoContext()`.
4. Strongly typed values in bodies travel as raw values through their generated `[JsonConverter]`: no registration. Bodies respect required constructor parameters and nullable annotations; an invalid value object or a missing member makes the message poison; a `null` in a non-nullable member throws on `Publish` (inside the transaction).
5. OpenTelemetry: `tracing.AddSource(MessagingTelemetry.ActivitySourceName)`, `metrics.AddMeter(MessagingTelemetry.MeterName)`.

## Use
```csharp
// OrdersModule.Install: explicit, no scanning, typed closures (no reflection at dispatch)
services.AddMessaging("orders", m => m
    .Publishes<OrderPaidIntegrationEvent>()                                  // wire name from OrderPaidIntegrationEvent.MessageType
    .On<PaymentSucceededIntegrationEvent>().HandleWith<MarkOrderPaid>()      // THandler : IIntegrationEventHandler<PaymentSucceededIntegrationEvent>
    .Handles<OrderPaid, PublishOrderPaid>()
    .UseInMemoryStores());

// Host
builder.AddModeratoMessaging(m => m.UseInProcess());

// Tests and tools: a deterministic flush instead of the background loop
await services.GetRequiredService<OutboxRelay>().RelayOnceAsync(cancellationToken);
```

|Registration|Lifetime|
|-|-|
|`IOutbox` keyed by module (`[FromKeyedServices("orders")]`)|Scoped|
|`IDomainEventDispatcher`; handlers of `HandleWith`/`Handles`|Scoped|
|`IMessagingRegistry`, `IMessagePump`, `OutboxRelay`, `IOutboxSignal`, relay hosted service|Singleton|

## Names
|What|Rule|Example|
|-|-|-|
|Message type|`static MessageType` on the contract (`IIntegrationEvent<TSelf>`); `MessageTypeName.Pattern`: `<module>.<kebab>[.<kebab>].v<n>` (MOD0601 at build, again at registration); `Publishes<T>()` requires the module prefix|`payments.payment-succeeded.v1`|
|Subscription|`<consuming module>.<message type>`; one per module and type|`orders.payments.payment-succeeded.v1`|
|Framework message family|`PublishesAs<T>(name)` / `SubscribesAs<T, THandler>(name)` (`[EditorBrowsable(Never)]`): framework message families only (`<module>.audit-recorded.v1`); never in application modules|`banking.audit-recorded.v1`|
|Envelope|`MessageId` Guid v7 (`TimeProvider`), `Source` = module, body = System.Text.Json web defaults + ID converters|`{"orderId":7,"amount":12.5}`|

## Configure
|Setting (`Moderato:Messaging:…`)|Default|Meaning|
|-|-|-|
|`Relay:IsEnabled`|`true`|Background relay in this host; off = only `RelayOnceAsync`|
|`Relay:BatchSize`|`100`|Messages per module per pass (1–10 000)|
|`Relay:PollingInterval`|`00:00:05`|Safety-net poll; a commit nudges at once (10 ms–1 h)|
|`Relay:LeaseDuration`|`00:01:00`|Batch invisible to other relays; then taken over (1 s–1 d)|
|`Relay:RetryBaseDelay`|`00:00:01`|Delay after the first failure|
|`Relay:RetryBackoffFactor`|`2`|Growth per failure (1–10)|
|`Relay:RetryMaxDelay`|`00:10:00`|Cap; must be ≥ base|
|`Relay:RetryJitterRatio`|`0.2`|Random share taken off each delay (0–1)|
|`Relay:MaxAttempts`|`20`|Then dead letter (defaults: ≈ 1.5–2 h of retries)|
|`Pump:MaxHandlerAttempts`|`3`|Runs per delivery on `MessageOutcome.Retry`|

Validated on start (generated data-annotation validators); `ConfigureRelay`/`ConfigurePump` change values after binding.

## Behaviour
|Case|Result|
|-|-|
|Transport confirms|Marked sent; never before|
|Transport throws|Whole batch failed: each message retried after `min(max, base·factor^(n-1))·(1−jitter·rnd)`|
|`SendFailure` transient / permanent|That message backs off / dead-lettered at once|
|`MaxAttempts` reached|Dead letter with the last error; `Error` log, `dead_lettered` counter|
|Crash after send, before mark|Lease expires, sent again; the inbox skips the duplicate|
|Two relays|A leased message is invisible to the other; lease expiry = takeover|
|One module's store fails|Logged; other modules continue|
|Host stops|Batch in flight finishes; the shutdown timeout cancels it (nothing marked, leases expire). Stopping again, concurrently or after dispose is a no-op|
|Delivery|New DI scope, `IContextPropagator.Restore`, consume activity, inbox `TryBegin`, handler, inbox `Complete`|
|Body is not the event|`Rejected` (dead letter), handler not called|
|Unknown subscription or type mismatch|`NoHandler` (dead letter)|
|Missing transport, outbox store of a publisher, inbox store of a subscriber|`InvalidOperationException` on start|
|Duplicate module, wire name, event type, subscription; domain event handled in two modules|`InvalidOperationException` (registration or start)|

## Telemetry
|Name|Kind|Tags|
|-|-|-|
|`message.publish` · `message.consume`|Producer · Consumer activity (`Moderato.Messaging`)|`messaging.destination.name`, `messaging.message.id`, `messaging.consumer.group.name`|
|`moderato.messaging.outbox.published` · `.failed` · `.dead_lettered`|Counters|`moderato.module`|
|`moderato.messaging.outbox.backlog` · `.oldest_age` (s) · `.dead_letters`|Gauges: alert on these|`moderato.module`|
|`moderato.messaging.consumer.deliveries` · `.retries`|Counters|`moderato.subscription`, `moderato.outcome`|

## Rules
- [Moderato.Messaging.Abstractions](Moderato.Messaging.Abstractions.md): ports, handler outcomes, adapter contract tests.
- [ADR-0019](../../../../../../docs/adr/0019-backend-messaging-abstraction.md) · [ADR-0021](../../../../../../docs/adr/0021-backend-reliability.md)
- [Observability](../../../../moderato-engineering/skills/observability/SKILL.md)
