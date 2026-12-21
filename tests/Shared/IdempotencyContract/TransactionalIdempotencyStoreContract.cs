using Microsoft.Extensions.Time.Testing;
using Moderato.Idempotency.Abstractions;

namespace Moderato.AspNetCore.Idempotency.Contract;

/// <summary>
/// A store whose claim commits with the handler's changes in one transaction (EF Core: the module's DbContext).
/// </summary>
public interface ITransactionalIdempotencyStoreFixture : IIdempotencyStoreFixture
{
    /// <summary>
    /// Makes a business change in the unit of work of <paramref name="store"/>, as a handler does between begin and
    /// complete: e.g. adds a row to the same DbContext and calls <c>SaveChangesAsync</c>.
    /// </summary>
    /// <param name="store">A store from <see cref="IIdempotencyStoreFixture.OpenStore"/>, after
    /// <c>BeginAsync</c>.</param>
    /// <param name="marker">Identifies the change.</param>
    /// <returns>A task.</returns>
    Task MakeBusinessChangeAsync(IIdempotencyStore store, string marker);

    /// <summary>
    /// Whether the change is committed, seen from a new unit of work. Must not wait for the open unit of work: read
    /// committed data only and skip what it holds (SQL Server: <c>WITH (READPAST)</c>).
    /// </summary>
    /// <param name="marker">The change.</param>
    /// <returns>Whether it is visible.</returns>
    Task<bool> IsCommittedAsync(string marker);

    /// <summary>
    /// Ends the unit of work of <paramref name="store"/> without complete or abandon: a crash, a disposed scope.
    /// </summary>
    /// <param name="store">The store.</param>
    /// <returns>A task.</returns>
    ValueTask EndUnitOfWorkAsync(IIdempotencyStore store);
}

/// <summary>
/// What a transactional <see cref="IIdempotencyStore"/> must do on top of <see cref="IdempotencyStoreContract"/>: the
/// business change, the key, the request hash and the response commit together, or not at all.
/// </summary>
public abstract class TransactionalIdempotencyStoreContract : IdempotencyStoreContract
{
    /// <summary>Creates an empty transactional store over <paramref name="time"/>.</summary>
    /// <param name="time">The clock of expiry.</param>
    /// <returns>The fixture.</returns>
    protected abstract Task<ITransactionalIdempotencyStoreFixture> CreateTransactionalFixtureAsync(
        FakeTimeProvider time);

    /// <inheritdoc/>
    protected sealed override async Task<IIdempotencyStoreFixture> CreateFixtureAsync(FakeTimeProvider time) =>
        await CreateTransactionalFixtureAsync(time);

    [Fact]
    public async Task Commits_the_business_change_with_the_completed_response()
    {
        await using var fixture = await CreateTransactionalFixtureAsync(Time);
        var key = NewKey();
        var store = fixture.OpenStore();
        await store.BeginAsync(Request(key), Token);
        await fixture.MakeBusinessChangeAsync(store, key.Key);

        await store.CompleteAsync(key, Response(201), Token);

        Assert.True(await fixture.IsCommittedAsync(key.Key));
        Assert.Equal(
            IdempotencyClaimStatus.Completed,
            (await fixture.OpenStore().BeginAsync(Request(key), Token)).Status);
    }

    [Fact]
    public async Task Hides_the_business_change_until_completed()
    {
        await using var fixture = await CreateTransactionalFixtureAsync(Time);
        var key = NewKey();
        var store = fixture.OpenStore();
        await store.BeginAsync(Request(key), Token);

        await fixture.MakeBusinessChangeAsync(store, key.Key);

        Assert.False(await fixture.IsCommittedAsync(key.Key));
        await store.AbandonAsync(key, Token);
    }

    [Fact]
    public async Task Rolls_back_the_business_change_when_abandoned()
    {
        await using var fixture = await CreateTransactionalFixtureAsync(Time);
        var key = NewKey();
        var store = fixture.OpenStore();
        await store.BeginAsync(Request(key), Token);
        await fixture.MakeBusinessChangeAsync(store, key.Key);

        await store.AbandonAsync(key, Token);

        Assert.False(await fixture.IsCommittedAsync(key.Key));
        Assert.Equal(
            IdempotencyClaimStatus.Claimed,
            (await fixture.OpenStore().BeginAsync(Request(key), Token)).Status);
    }

    [Fact]
    public async Task Forgets_a_claim_whose_unit_of_work_ended_without_completing()
    {
        await using var fixture = await CreateTransactionalFixtureAsync(Time);
        var key = NewKey();
        var store = fixture.OpenStore();
        await store.BeginAsync(Request(key), Token);
        await fixture.MakeBusinessChangeAsync(store, key.Key);

        await fixture.EndUnitOfWorkAsync(store);

        Assert.False(await fixture.IsCommittedAsync(key.Key));
        Assert.Equal(
            IdempotencyClaimStatus.Claimed,
            (await fixture.OpenStore().BeginAsync(Request(key), Token)).Status);
    }
}
