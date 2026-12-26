using System.Diagnostics.CodeAnalysis;

namespace Moderato.Domain;

/// <summary>
/// Base class of every aggregate: carries the stored <see cref="Version"/> (optimistic concurrency, ETag)
/// and collects the <see cref="IDomainEvent"/>s the aggregate raises until the repository dequeues them.
/// </summary>
[SuppressMessage(
    "Design",
    "CA1033:Interface methods should be callable by child types",
    Justification = "Deliberate: only infrastructure may set the stored version; derived domain code must not.")]
public abstract class AggregateRoot : IVersionedAggregate
{
    private readonly List<IDomainEvent> _events = [];

    /// <summary>Creates a new aggregate that is not stored yet (version 0).</summary>
    protected AggregateRoot()
    {
    }

    /// <summary>Rehydrates an aggregate from the store.</summary>
    /// <param name="version">The stored version.</param>
    protected AggregateRoot(long version) => Version = version;

    /// <summary>The version as stored; changed only by the infrastructure after a successful save.</summary>
    public long Version { get; private set; }

    /// <summary>The events raised since the aggregate was loaded or last dequeued.</summary>
    public IReadOnlyList<IDomainEvent> Events => _events;

    /// <summary>Returns the raised events and clears them, so each event is published once.</summary>
    /// <returns>The events in the order they were raised.</returns>
    public IReadOnlyList<IDomainEvent> DequeueEvents()
    {
        var events = _events.ToArray();
        _events.Clear();
        return events;
    }

    /// <summary>Records a domain event.</summary>
    /// <param name="domainEvent">The event that happened.</param>
    [SuppressMessage(
        "Design",
        "CA1030:Use events where appropriate",
        Justification = "Raise records a domain event; it is not a .NET event.")]
    protected void Raise(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        _events.Add(domainEvent);
    }

    void IVersionedAggregate.AcceptStoredVersion(long version) => Version = version;
}
