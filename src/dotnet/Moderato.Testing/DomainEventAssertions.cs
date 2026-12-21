using Moderato.Domain;
using Xunit;

namespace Moderato.Testing;

/// <summary>
/// Assertions on the domain events an aggregate raised (<c>dotnet-testing</c> skill: xUnit <c>Assert</c> plus own
/// extensions).
/// </summary>
public static class DomainEventAssertions
{
    /// <summary>
    /// Asserts that exactly one event of type <typeparamref name="TEvent"/> was raised and returns it. Events of other
    /// types are ignored.
    /// </summary>
    /// <typeparam name="TEvent">The expected event type.</typeparam>
    /// <param name="aggregate">The aggregate under test.</param>
    /// <returns>The raised event, for further assertions on its data.</returns>
    public static TEvent AssertRaised<TEvent>(this AggregateRoot aggregate)
        where TEvent : IDomainEvent
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        return Assert.Single(aggregate.Events.OfType<TEvent>());
    }

    /// <summary>Asserts that the aggregate raised no events at all.</summary>
    /// <param name="aggregate">The aggregate under test.</param>
    public static void AssertNoEventsRaised(this AggregateRoot aggregate)
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        Assert.Empty(aggregate.Events);
    }
}
