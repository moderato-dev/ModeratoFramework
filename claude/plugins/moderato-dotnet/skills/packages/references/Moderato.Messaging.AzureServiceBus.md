# Moderato.Messaging.AzureServiceBus

The Azure Service Bus transport: a topic per publishing module, a session subscription per consuming module and message type, topology computed from the messaging registry (Bicep input, emulator config, convention test).

## Install
1. `<PackageReference Include="Moderato.Messaging.AzureServiceBus" />` in the host.
2. Host: `builder.AddModeratoMessaging(m => m.UseAzureServiceBus())` instead of `UseInProcess()`; module code does not change.
3. Azure: `Moderato:Messaging:AzureServiceBus:FullyQualifiedNamespace` + a `TokenCredential` in DI (`ManagedIdentityCredential`, Azure.Identity, in the host). Dev: `ConnectionStringName` → emulator.
4. Optional metrics: the settlements counter is on the `Moderato.Messaging` meter.

## Use
```csharp
// Azure: managed identity, entities from Bicep
builder.Services.AddSingleton<TokenCredential>(new ManagedIdentityCredential(clientId));
builder.AddModeratoMessaging(m => m.UseAzureServiceBus());   // FullyQualifiedNamespace from configuration

// Dev against the emulator (compose profile "servicebus"): create missing entities on start
builder.AddModeratoMessaging(m => m.UseAzureServiceBus(options =>
{
    options.ConnectionStringName = "servicebus";
    options.AdministrationConnectionStringName = "servicebus-admin";   // emulator: Endpoint=sb://localhost:5300;…
    options.IsProvisioningEnabled = true;
}));

// Convention test: the JSON Bicep loads matches the registry
var topology = host.Services.GetRequiredService<ServiceBusTopology>();
Assert.Empty(topology.FindDifferences(File.ReadAllText("infra/servicebus-topology.json")));
```

## Topology
`ServiceBusTopology.FromRegistry(registry, settings)`: pure, ordinal name order; also in DI per host.

|Entity|Name|Settings|
|-|-|-|
|Topic|Publishing module = module prefix of the wire name (`payments`); topics also for subscribed types published elsewhere|Duplicate detection on (`DuplicateDetectionWindow`), `MessageTimeToLive`, support ordering|
|Subscription|Registry name `<consumer>.<messageType>` (`orders.payments.payment-succeeded.v1`)|Sessions required, `MaxDeliveryCount`, `LockDuration`, `MessageTimeToLive`, dead-letter on expiry and filter errors|
|Rule|`$Default` (replaces ARM's catch-all)|Correlation filter `Subject` (ARM `label`) = message type: cheaper than SQL, no parsing|
|Too long|`ServiceBusNames.Fit`: first chars (no trailing `.-_`) + `-` + 8 hex of SHA-256 of the full name|Subscription ≤ 50, topic ≤ 260, session ID ≤ 128|
|Collision|Names that differ only in case|`InvalidOperationException` (Service Bus ignores case)|

|Output|Use|
|-|-|
|`ToJson()`|`topics[]`, `subscriptions[]` with ARM `properties` and `rule`; Bicep `loadJsonContent` loops over them|
|`ToEmulatorConfig()`|Emulator `Config.json` (namespace `sbemulatorns`, TTL capped 1 h, duplicate window 5 min)|
|`FindDifferences(json)`|Missing, extra (`not in the registry`) and differing entities, properties and rules|
|`IsProvisioningEnabled`|Dev only: creates missing topics/subscriptions/rules via the administration client; never changes or deletes|

Bicep (namespace `sbns-<workload>-<env>-<region>-<nr>`, Standard or Premium, `disableLocalAuth: true`, roles *Data Sender* + *Data Receiver* for the app identity, no Manage):

```bicep
var topology = loadJsonContent('servicebus-topology.json')
resource topics 'Microsoft.ServiceBus/namespaces/topics@2024-01-01' = [for t in topology.topics: { parent: namespace, name: t.name, properties: t.properties }]
resource subscriptions 'Microsoft.ServiceBus/namespaces/topics/subscriptions@2024-01-01' = [for s in topology.subscriptions: {
  name: '${namespace.name}/${s.topic}/${s.name}', properties: s.properties, dependsOn: [topics] }]
resource rules 'Microsoft.ServiceBus/namespaces/topics/subscriptions/rules@2024-01-01' = [for s in topology.subscriptions: {
  name: '${namespace.name}/${s.topic}/${s.name}/${s.rule.name}', properties: s.rule.properties, dependsOn: [subscriptions] }]
```

## Wire format
|Envelope|Service Bus message|
|-|-|
|`MessageId`|`MessageId` (broker duplicate detection; inbox key)|
|`Type`|`Subject` (the filter)|
|`Body`|Body bytes as is, `ContentType` `application/json`|
|`PartitionKey`|`SessionId` (fitted to 128) + `cloudEvents:partitionkey`; none ⇒ `SessionId` = message ID|
|`Source`, `OccurredAt`|`cloudEvents:source`, `cloudEvents:time` (ISO 8601 round-trip)|
|`Headers`|Application properties as is; `traceparent` also as `Diagnostic-Id`|

## Behaviour
|Case|Result|
|-|-|
|Send|Grouped by topic (concurrent), one cached sender per topic, `ServiceBusMessageBatch` up to the size limit (≤ 100 messages), batch order kept|
|Too large for an empty batch, or `MessageSizeExceeded` for one message|`SendFailure` permanent (outbox dead letter)|
|Any other send error|Transient for that batch and the rest of its topic (held back: no later message overtakes)|
|Receive|One session processor per subscription; one message at a time per session (= partition key, in order), `MaxConcurrentSessions` in parallel|
|`Handled`, `Duplicate`|Complete|
|`Rejected`, `NoHandler`|Dead-letter at once: reason `Rejected`/`NoHandler`, description = the pump's reason|
|Not an envelope (no GUID id, no subject/source/time)|Dead-letter, reason `InvalidEnvelope`|
|Handler throws|Wait `RetryBaseDelay·2^(n-1)` (≤ `RetryMaxDelay`, lock renewed), then abandon; the broker dead-letters after `MaxDeliveryCount`|
|Message without partition key|Session released after settling: the processor takes the next session at once|
|Trace|Handler runs outside the SDK's process activity; `message.consume` continues the envelope's `traceparent` (no second parent)|
|Stop|Processors stop taking messages, handlers in flight finish; a running backoff abandons at once; the shutdown timeout cancels handlers. Stopping again, concurrently or after dispose is a no-op|

## Configure
|Setting (`Moderato:Messaging:AzureServiceBus:…`)|Default|Meaning|
|-|-|-|
|`ConnectionStringName` · `FullyQualifiedNamespace`|—|Exactly one: connection string by name (dev) or namespace + `TokenCredential` (Azure)|
|`AdministrationConnectionStringName`|connection string|For provisioning (emulator management port 5300)|
|`IsProvisioningEnabled`|`false`|Dev only, see above|
|`IsReceivingEnabled`|`true`|`false`: the host only sends (a web host whose worker host handles the subscriptions, `Host:BackgroundWork` = `Worker`, ADR-0044); provisioning still runs|
|`Topology:MaxDeliveryCount`|`10`|1–2000|
|`Topology:LockDuration`|`00:01:00`|5 s–5 min, renewed while handling|
|`Topology:DuplicateDetectionWindow`|`00:10:00`|20 s–7 d (emulator ≤ 5 min)|
|`Topology:MessageTimeToLive`|`14.00:00:00`|Then dead-lettered (emulator ≤ 1 h)|
|`MaxConcurrentSessions`|`8`|Partition keys in parallel per subscription (emulator: fewer from 19 subscriptions on, 150 in total)|
|`PrefetchCount`|`0`|Per session receiver|
|`SessionIdleTimeout`|`00:00:01`|Wait for more messages of a key before taking another session|
|`MaxAutoLockRenewalDuration`|`00:05:00`|Must exceed `RetryMaxDelay`|
|`RetryBaseDelay` · `RetryMaxDelay`|`00:00:01` · `00:01:00`|Backoff before abandoning|

Validated on start (generated data-annotation validator); a missing connection string or credential fails the start. `Credential` is code only.

## Dead letters
`IDeadLetters` (singleton) reads the `$DeadLetterQueue` of every subscription of the topology. ID = `<topic>/<subscription>/<sequence>`. Replay resends the message to its topic with its session and properties (tenant included) under a new broker `MessageId` (the topic's duplicate detection would silently drop the old one); the envelope ID travels in `cloudEvents:originalid`, which the envelope mapping reads, so consumers' inboxes still drop what a subscription already handled. Then it completes the dead letter. Discard completes it. Whoever locks the dead letter handles it; the other caller gets `false`. Finding one locks the dead letters before it until the wanted one is found, then releases them.

## Emulator
- `mcr.microsoft.com/azure-messaging/servicebus-emulator` + SQL Server companion; Docker host only, never the devcontainer (ADR-0017). Example: `tests/Moderato.Messaging.AzureServiceBus.Tests/Infrastructure/`.
- Limits: one namespace, 50 entities, 256 KB messages, TTL ≤ 1 h, duplicate window ≤ 5 min, no partitioned entities, no Entra ID, 199 links per connection; admin API on port 5300 (.NET SDK).
- The shared `MessageTransportContract` runs against it (slow tests).

## Rules
- [Moderato.Messaging](Moderato.Messaging.md) · [ports and contract tests](Moderato.Messaging.Abstractions.md)
- [ADR-0019](../../../../../../docs/adr/0019-backend-messaging-abstraction.md) · [ADR-0021](../../../../../../docs/adr/0021-backend-reliability.md) · [ADR-0017](../../../../../../docs/adr/0017-framework-devcontainer-and-local-dependencies.md)
- [Azure Bicep](../../../../moderato-azure/skills/azure-bicep/SKILL.md): only Bicep, no secrets, managed identities.
