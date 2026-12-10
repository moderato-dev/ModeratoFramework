using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging.Contract;

/// <summary>An inbox store under test, over one shared database (or memory).</summary>
public interface IInboxStoreFixture : IAsyncDisposable
{
    /// <summary>A store in a new unit of work (a new DI scope / DbContext), as the pump uses one per delivery.</summary>
    /// <returns>The store.</returns>
    IInboxStore OpenStore();
}

/// <summary>What every <see cref="IInboxStore"/> must do. Derive and create an empty store in <see cref="CreateFixtureAsync"/>.</summary>
public abstract class InboxStoreContract
{
    private const string Subscription = "alpha.contract.happened.v1";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Creates an empty store.</summary>
    /// <returns>The fixture.</returns>
    protected abstract Task<IInboxStoreFixture> CreateFixtureAsync();

    [Fact]
    public async Task Begins_a_message_it_has_not_seen()
    {
        await using var fixture = await CreateFixtureAsync();

        Assert.True(await fixture.OpenStore().TryBeginAsync(Subscription, Guid.CreateVersion7(), Token));
    }

    [Fact]
    public async Task Treats_a_completed_message_as_a_duplicate_in_a_later_unit_of_work()
    {
        await using var fixture = await CreateFixtureAsync();
        var messageId = Guid.CreateVersion7();
        var first = fixture.OpenStore();
        Assert.True(await first.TryBeginAsync(Subscription, messageId, Token));

        await first.CompleteAsync(Subscription, messageId, Token);

        Assert.False(await fixture.OpenStore().TryBeginAsync(Subscription, messageId, Token));
    }

    [Fact]
    public async Task Forgets_a_message_that_was_begun_but_never_completed()
    {
        await using var fixture = await CreateFixtureAsync();
        var messageId = Guid.CreateVersion7();

        Assert.True(await fixture.OpenStore().TryBeginAsync(Subscription, messageId, Token));

        Assert.True(await fixture.OpenStore().TryBeginAsync(Subscription, messageId, Token));
    }

    [Fact]
    public async Task Keeps_subscriptions_apart()
    {
        await using var fixture = await CreateFixtureAsync();
        var messageId = Guid.CreateVersion7();
        var store = fixture.OpenStore();
        Assert.True(await store.TryBeginAsync(Subscription, messageId, Token));
        await store.CompleteAsync(Subscription, messageId, Token);

        Assert.True(await fixture.OpenStore().TryBeginAsync("beta.contract.happened.v1", messageId, Token));
    }

    [Fact]
    public async Task Keeps_messages_apart()
    {
        await using var fixture = await CreateFixtureAsync();
        var store = fixture.OpenStore();
        var completed = Guid.CreateVersion7();
        Assert.True(await store.TryBeginAsync(Subscription, completed, Token));
        await store.CompleteAsync(Subscription, completed, Token);

        Assert.True(await fixture.OpenStore().TryBeginAsync(Subscription, Guid.CreateVersion7(), Token));
    }
}
