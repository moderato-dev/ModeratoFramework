using Moderato.Domain;
using Xunit;
using Xunit.Sdk;

namespace Moderato.Testing.Tests;

public sealed class AssertingDomainEvents
{
    private sealed record AccountOpened(string Name) : IDomainEvent;

    private sealed record AccountClosed : IDomainEvent;

    private sealed class Account : AggregateRoot
    {
        public void Open(string name) => Raise(new AccountOpened(name));

        public void Close() => Raise(new AccountClosed());
    }

    [Fact]
    public void Returns_the_single_event_of_the_expected_type()
    {
        var account = new Account();
        account.Open("Savings");
        account.Close();

        var opened = account.AssertRaised<AccountOpened>();

        Assert.Equal("Savings", opened.Name);
    }

    [Fact]
    public void Fails_when_the_event_was_not_raised() =>
        Assert.ThrowsAny<XunitException>(() => new Account().AssertRaised<AccountOpened>());

    [Fact]
    public void Fails_when_the_event_was_raised_more_than_once()
    {
        var account = new Account();
        account.Open("One");
        account.Open("Two");

        Assert.ThrowsAny<XunitException>(() => account.AssertRaised<AccountOpened>());
    }

    [Fact]
    public void Passes_when_an_aggregate_raised_no_events() => new Account().AssertNoEventsRaised();

    [Fact]
    public void Fails_when_no_events_were_expected_but_one_was_raised()
    {
        var account = new Account();
        account.Close();

        Assert.ThrowsAny<XunitException>(account.AssertNoEventsRaised);
    }
}
