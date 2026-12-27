using Xunit;

namespace Moderato.Domain.Tests;

public sealed class AnAggregate
{
    private sealed record Opened(string Name) : IDomainEvent;

    private sealed record Closed : IDomainEvent;

    private sealed class Account : AggregateRoot
    {
        public Account()
        {
        }

        public Account(long version) : base(version)
        {
        }

        public void Open(string name) => Raise(new Opened(name));

        public void Close() => Raise(new Closed());

        public void GuardOthers() => MarkChanged();

        public void RaiseNothing() => Raise(null!);
    }

    [Fact]
    public void Starts_at_version_zero_when_new() => Assert.Equal(0, new Account().Version);

    [Fact]
    public void Keeps_the_stored_version_it_is_loaded_with() => Assert.Equal(7, new Account(7).Version);

    [Fact]
    public void Starts_without_events() => Assert.Empty(new Account().Events);

    [Fact]
    public void Collects_the_events_it_raises_in_order()
    {
        var account = new Account();
        account.Open("Savings");
        account.Close();

        Assert.Collection(account.Events,
            e => Assert.Equal(new Opened("Savings"), e),
            e => Assert.IsType<Closed>(e));
    }

    [Fact]
    public void Hands_over_its_events_once_when_they_are_dequeued()
    {
        var account = new Account();
        account.Open("Savings");

        var dequeued = account.DequeueEvents();

        Assert.Single(dequeued);
        Assert.Empty(account.Events);
        Assert.Empty(account.DequeueEvents());
    }

    [Fact]
    public void Keeps_dequeued_events_after_new_ones_are_raised()
    {
        var account = new Account();
        account.Open("Savings");
        var dequeued = account.DequeueEvents();

        account.Close();

        Assert.Single(dequeued);
    }

    [Fact]
    public void Rejects_a_null_event() => Assert.Throws<ArgumentNullException>(() => new Account().RaiseNothing());

    [Fact]
    public void Takes_the_new_version_from_the_infrastructure_after_a_save()
    {
        var account = new Account(3);

        ((IVersionedAggregate)account).AcceptStoredVersion(4);

        Assert.Equal(4, account.Version);
    }

    [Fact]
    public void Stays_marked_as_changed_until_it_is_saved()
    {
        var account = new Account(3);
        var stored = (IVersionedAggregate)account;
        Assert.False(stored.IsMarkedChanged);

        account.GuardOthers();
        Assert.True(stored.IsMarkedChanged);

        stored.AcceptStoredVersion(4);
        Assert.False(stored.IsMarkedChanged);
    }
}
