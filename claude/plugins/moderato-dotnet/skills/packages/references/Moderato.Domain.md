# Moderato.Domain

The aggregate base class and the domain-event marker. BCL only; nothing else (no entity base, generic repository or domain services).

## Install
1. `<PackageReference Include="Moderato.Domain" />` (or via `Moderato.Layer.Domain`)
2. No registration.

## Use
```csharp
public sealed record AccountOpened(string Name) : IDomainEvent;

public sealed class Account : AggregateRoot
{
    public Account() { }                             // new aggregate: Version 0
    public Account(long version) : base(version) { } // rehydrated from the store

    public void Open(string name) => Raise(new AccountOpened(name));
}
```

|Member|Meaning|
|-|-|
|`long Version { get; }`|Stored version; feeds optimistic concurrency and the ETag|
|`Events`|Events raised since load / last dequeue|
|`DequeueEvents()`|Returns the events and clears them (repository, same transaction as the outbox)|
|`Raise(IDomainEvent)`|`protected`; the only way an event is added|
|`MarkChanged()`|`protected`; none of its own data changed, but the save of another aggregate raises its version too (a rule it guards over others); cleared by the save|

## After a save
- The version is read-only to domain code. The repository passes `Version` as the EF original value.
- Only when the same instance is used after saving: `((IVersionedAggregate)aggregate).AcceptStoredVersion(newVersion)`. `AggregateRoot` implements it explicitly, so it is not visible on the aggregate type.
- Usual flow: each request reloads the aggregate, so the next version is read from the store.

## Rules
- [Domain modelling](../../dotnet-backend/references/domain-modelling.md)
- [Example: domain](../../dotnet-backend/references/example-domain.md)
- [Example: repository](../../dotnet-backend/references/example-infrastructure.md)
