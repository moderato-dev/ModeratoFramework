using System.Text;
using Microsoft.Extensions.Time.Testing;
using Moderato.Idempotency.Abstractions;

namespace Moderato.AspNetCore.Idempotency.Contract;

/// <summary>An idempotency store under test, over one shared database (or memory).</summary>
public interface IIdempotencyStoreFixture : IAsyncDisposable
{
    /// <summary>A store in a new unit of work (a new DI scope / DbContext): like a separate request.</summary>
    /// <returns>The store.</returns>
    IIdempotencyStore OpenStore();
}

/// <summary>
/// What every <see cref="IIdempotencyStore"/> must do. Derive and create an empty store over the given
/// <see cref="FakeTimeProvider"/> in <see cref="CreateFixtureAsync"/>; the store must take all its time from it.
/// </summary>
public abstract class IdempotencyStoreContract
{
    /// <summary>The start of the fake clock.</summary>
    protected static readonly DateTimeOffset Start = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private static readonly TimeSpan Retention = TimeSpan.FromHours(24);

    /// <summary>The fake clock the store runs on.</summary>
    protected FakeTimeProvider Time { get; } = new(Start);

    /// <summary>The test's cancellation token.</summary>
    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Creates an empty store over <paramref name="time"/>.</summary>
    /// <param name="time">The clock of expiry.</param>
    /// <returns>The fixture.</returns>
    protected abstract Task<IIdempotencyStoreFixture> CreateFixtureAsync(FakeTimeProvider time);

    [Fact]
    public async Task Claims_a_key_it_has_not_seen()
    {
        await using var fixture = await CreateFixtureAsync(Time);

        var claim = await fixture.OpenStore().BeginAsync(Request(NewKey()), Token);

        Assert.Equal(IdempotencyClaimStatus.Claimed, claim.Status);
        Assert.Null(claim.Response);
    }

    [Fact]
    public async Task Reports_in_flight_while_another_unit_of_work_holds_the_claim()
    {
        await using var fixture = await CreateFixtureAsync(Time);
        var key = NewKey();
        Assert.Equal(
            IdempotencyClaimStatus.Claimed,
            (await fixture.OpenStore().BeginAsync(Request(key), Token)).Status);

        var second = await fixture.OpenStore().BeginAsync(Request(key), Token);

        Assert.Equal(IdempotencyClaimStatus.InFlight, second.Status);
    }

    [Fact]
    public async Task Replays_the_completed_response_in_a_later_unit_of_work()
    {
        await using var fixture = await CreateFixtureAsync(Time);
        var key = NewKey();
        var store = fixture.OpenStore();
        await store.BeginAsync(Request(key), Token);
        var response = Response(201);

        await store.CompleteAsync(key, response, Token);
        var replay = await fixture.OpenStore().BeginAsync(Request(key), Token);

        Assert.Equal(IdempotencyClaimStatus.Completed, replay.Status);
        Assert.NotNull(replay.Response);
        Assert.Equal(201, replay.Response.StatusCode);
        Assert.Equal(response.Headers, replay.Response.Headers);
        Assert.Equal(response.Body.ToArray(), replay.Response.Body.ToArray());
    }

    [Fact]
    public async Task Reports_a_reused_key_for_another_request()
    {
        await using var fixture = await CreateFixtureAsync(Time);
        var key = NewKey();
        await CompleteAsync(fixture, key);

        var claim = await fixture.OpenStore().BeginAsync(Request(key, requestHash: "other-body"), Token);

        Assert.Equal(IdempotencyClaimStatus.KeyReused, claim.Status);
        Assert.Null(claim.Response);
    }

    [Fact]
    public async Task Forgets_an_abandoned_claim()
    {
        await using var fixture = await CreateFixtureAsync(Time);
        var key = NewKey();
        var store = fixture.OpenStore();
        await store.BeginAsync(Request(key), Token);

        await store.AbandonAsync(key, Token);

        Assert.Equal(
            IdempotencyClaimStatus.Claimed,
            (await fixture.OpenStore().BeginAsync(Request(key, "other-body"), Token)).Status);
    }

    [Fact]
    public async Task Keeps_a_completed_response_until_it_expires()
    {
        await using var fixture = await CreateFixtureAsync(Time);
        var key = NewKey();
        await CompleteAsync(fixture, key);

        Time.Advance(Retention - TimeSpan.FromSeconds(1));

        Assert.Equal(
            IdempotencyClaimStatus.Completed,
            (await fixture.OpenStore().BeginAsync(Request(key), Token)).Status);
    }

    [Fact]
    public async Task Treats_an_expired_record_as_absent()
    {
        await using var fixture = await CreateFixtureAsync(Time);
        var key = NewKey();
        await CompleteAsync(fixture, key);

        Time.Advance(Retention);

        Assert.Equal(
            IdempotencyClaimStatus.Claimed,
            (await fixture.OpenStore().BeginAsync(Request(key, "other-body"), Token)).Status);
    }

    [Theory]
    [InlineData(TestTenants.Globex, "user-1", "POST /accounts", "key-1")]
    [InlineData(null, "user-1", "POST /accounts", "key-1")]
    [InlineData(TestTenants.Acme, "user-2", "POST /accounts", "key-1")]
    [InlineData(TestTenants.Acme, null, "POST /accounts", "key-1")]
    [InlineData(TestTenants.Acme, "user-1", "POST /customers", "key-1")]
    [InlineData(TestTenants.Acme, "user-1", "POST /accounts", "key-2")]
    public async Task Keeps_tenants_users_endpoints_and_keys_apart(
        string? tenantId,
        string? userId,
        string endpoint,
        string key)
    {
        await using var fixture = await CreateFixtureAsync(Time);
        var suffix = Guid.CreateVersion7().ToString("N");
        await CompleteAsync(fixture, new IdempotencyKey(
            Guid.Parse(TestTenants.Acme),
            "user-1",
            "POST /accounts",
            "key-1" + suffix));

        var claim = await fixture.OpenStore().BeginAsync(
            Request(new IdempotencyKey(
                tenantId is null ? null : Guid.Parse(tenantId),
                userId,
                endpoint,
                key + suffix)),
            Token);

        Assert.Equal(IdempotencyClaimStatus.Claimed, claim.Status);
    }

    [Fact]
    public async Task Lets_one_of_concurrent_claims_win()
    {
        await using var fixture = await CreateFixtureAsync(Time);
        var key = NewKey();
        var stores = Enumerable.Range(0, 8).Select(_ => fixture.OpenStore()).ToList();

        var claims = await Task.WhenAll(
            stores.Select(store => Task.Run(() => store.BeginAsync(Request(key), Token), Token)));

        Assert.Single(claims, claim => claim.Status == IdempotencyClaimStatus.Claimed);
        Assert.All(claims.Where(claim => claim.Status != IdempotencyClaimStatus.Claimed),
            claim => Assert.Equal(IdempotencyClaimStatus.InFlight, claim.Status));
    }

    /// <summary>
    /// A unique key in the scope of tenant <c>acme</c>, user <c>user-1</c>, endpoint <c>POST /accounts</c>.
    /// </summary>
    /// <returns>The key.</returns>
    protected static IdempotencyKey NewKey() =>
        new(Guid.Parse(TestTenants.Acme), "user-1", "POST /accounts", Guid.CreateVersion7().ToString());

    /// <summary>A request with this key, expiring after the default retention from now.</summary>
    /// <param name="key">The key.</param>
    /// <param name="requestHash">The request hash.</param>
    /// <returns>The request.</returns>
    protected IdempotencyRequest Request(IdempotencyKey key, string requestHash = "body-1") =>
        new(key, requestHash, Time.GetUtcNow() + Retention);

    /// <summary>A stored response with a <c>Location</c>, an <c>ETag</c> and a JSON body.</summary>
    /// <param name="status">The status.</param>
    /// <returns>The response.</returns>
    protected static IdempotentResponse Response(int status) => new(
        status,
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Content-Type"] = "application/json; charset=utf-8",
            ["Location"] = "/accounts/42",
            ["ETag"] = "\"1\"",
        },
        Encoding.UTF8.GetBytes("""{"accountId":42}"""));

    /// <summary>Begins and completes <paramref name="key"/> in one unit of work.</summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="key">The key.</param>
    /// <returns>A task.</returns>
    protected async Task CompleteAsync(IIdempotencyStoreFixture fixture, IdempotencyKey key)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        var store = fixture.OpenStore();
        Assert.Equal(IdempotencyClaimStatus.Claimed, (await store.BeginAsync(Request(key), Token)).Status);
        await store.CompleteAsync(key, Response(201), Token);
    }
}
