using Microsoft.Extensions.Time.Testing;

namespace Moderato.Messaging.Contract;

/// <summary>A store under test, over one shared database (or memory).</summary>
public interface IOutboxStoreFixture : IAsyncDisposable
{
    /// <summary>
    /// A store in a new unit of work (a new DI scope / DbContext): like a separate request or relay instance.
    /// </summary>
    /// <returns>The store.</returns>
    IOutboxStore OpenStore();

    /// <summary>
    /// Commits what was appended through <paramref name="store"/> (<c>SaveChanges</c>); nothing for a store without
    /// transactions.
    /// </summary>
    /// <param name="store">A store from <see cref="OpenStore"/>.</param>
    /// <returns>A task that completes when committed.</returns>
    Task CommitAsync(IOutboxStore store);
}

/// <summary>
/// What every <see cref="IOutboxStore"/> must do. Derive and create the store over the given
/// <see cref="FakeTimeProvider"/> in <see cref="CreateFixtureAsync"/>; the store must take all its time from that
/// <see cref="TimeProvider"/>.
/// </summary>
public abstract class OutboxStoreContract
{
    private static readonly DateTimeOffset Start = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Lease = TimeSpan.FromSeconds(30);

    private readonly FakeTimeProvider _time = new(Start);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Creates an empty store over <paramref name="time"/>.</summary>
    /// <param name="time">The clock of leases and retry times.</param>
    /// <returns>The fixture.</returns>
    protected abstract Task<IOutboxStoreFixture> CreateFixtureAsync(FakeTimeProvider time);

    [Fact]
    public async Task Leases_committed_messages_oldest_first()
    {
        await using var fixture = await CreateFixtureAsync(_time);
        var later = Envelope(Start.AddSeconds(2));
        var oldest = Envelope(Start);
        var middle = Envelope(Start.AddSeconds(1));
        await AppendAsync(fixture, later, oldest, middle);

        var leased = await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token);

        Assert.Equal([oldest.MessageId, middle.MessageId, later.MessageId], leased.Select(m => m.Envelope.MessageId));
    }

    [Fact]
    public async Task Keeps_append_order_for_messages_of_the_same_time()
    {
        await using var fixture = await CreateFixtureAsync(_time);
        var messages = Enumerable.Range(0, 5).Select(_ => Envelope(Start)).ToArray();
        await AppendAsync(fixture, messages);

        var leased = await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token);

        Assert.Equal(messages.Select(m => m.MessageId), leased.Select(m => m.Envelope.MessageId));
    }

    [Fact]
    public async Task Leases_at_most_the_requested_number()
    {
        await using var fixture = await CreateFixtureAsync(_time);
        await AppendAsync(fixture, Envelope(Start), Envelope(Start), Envelope(Start));

        Assert.Equal(2, (await fixture.OpenStore().LeaseBatchAsync(2, Lease, Token)).Count);
        Assert.Single(await fixture.OpenStore().LeaseBatchAsync(2, Lease, Token));
    }

    [Fact]
    public async Task Leases_nothing_when_empty()
    {
        await using var fixture = await CreateFixtureAsync(_time);

        Assert.Empty(await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token));
    }

    [Fact]
    public async Task Hands_a_leased_message_to_no_other_relay_until_the_lease_expires()
    {
        await using var fixture = await CreateFixtureAsync(_time);
        var message = Envelope(Start);
        await AppendAsync(fixture, message);

        Assert.Single(await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token));
        Assert.Empty(await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token));
        _time.Advance(Lease - TimeSpan.FromSeconds(1));
        Assert.Empty(await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token));
        _time.Advance(TimeSpan.FromSeconds(1));
        var takenOver = Assert.Single(await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token));

        Assert.Equal(message.MessageId, takenOver.Envelope.MessageId);
        Assert.Equal(0, takenOver.FailedAttempts);
    }

    [Fact]
    public async Task Never_hands_one_message_to_two_concurrent_relays()
    {
        await using var fixture = await CreateFixtureAsync(_time);
        await AppendAsync(fixture, [.. Enumerable.Range(0, 50).Select(_ => Envelope(Start))]);

        var leases = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(
                _ => Task.Run(() => fixture.OpenStore().LeaseBatchAsync(10, Lease, Token), Token)));

        var ids = leases.SelectMany(batch => batch).Select(m => m.Envelope.MessageId).ToList();
        Assert.Equal(50, ids.Count);
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public async Task Never_leases_a_sent_message_again()
    {
        await using var fixture = await CreateFixtureAsync(_time);
        var message = Envelope(Start);
        await AppendAsync(fixture, message);
        await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token);

        await fixture.OpenStore().MarkSentAsync([message.MessageId], Token);
        await fixture.OpenStore().MarkSentAsync([message.MessageId], Token);
        _time.Advance(Lease * 2);

        Assert.Empty(await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token));
    }

    [Fact]
    public async Task Leases_a_failed_message_again_from_its_retry_time_with_its_attempts()
    {
        await using var fixture = await CreateFixtureAsync(_time);
        var message = Envelope(Start);
        await AppendAsync(fixture, message);
        await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token);

        await fixture.OpenStore().MarkFailedAsync(
            message.MessageId,
            "Broker unreachable.",
            Start.AddSeconds(10),
            Token);

        _time.Advance(TimeSpan.FromSeconds(9));
        Assert.Empty(await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token));
        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, Assert.Single(await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token)).FailedAttempts);
    }

    [Fact]
    public async Task Releases_the_lease_of_a_failed_message()
    {
        await using var fixture = await CreateFixtureAsync(_time);
        var message = Envelope(Start);
        await AppendAsync(fixture, message);
        await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token);

        await fixture.OpenStore().MarkFailedAsync(message.MessageId, "Try again now.", Start, Token);

        Assert.Single(await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token));
    }

    [Fact]
    public async Task Counts_every_failed_attempt()
    {
        await using var fixture = await CreateFixtureAsync(_time);
        var message = Envelope(Start);
        await AppendAsync(fixture, message);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token);
            await fixture.OpenStore().MarkFailedAsync(
                message.MessageId,
                $"Failure {attempt}.",
                _time.GetUtcNow(),
                Token);
        }

        Assert.Equal(3, Assert.Single(await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token)).FailedAttempts);
    }

    [Fact]
    public async Task Never_leases_a_dead_lettered_message_again()
    {
        await using var fixture = await CreateFixtureAsync(_time);
        var message = Envelope(Start);
        await AppendAsync(fixture, message);
        await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token);

        await fixture.OpenStore().MarkFailedAsync(message.MessageId, "orders.not-found", retryAt: null, Token);
        _time.Advance(TimeSpan.FromDays(1));

        Assert.Empty(await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token));
        Assert.Equal(new OutboxBacklog(0, 1, null), await fixture.OpenStore().GetBacklogAsync(Token));
    }

    [Fact]
    public async Task Keeps_a_sent_message_sent_when_a_late_failure_arrives()
    {
        await using var fixture = await CreateFixtureAsync(_time);
        var message = Envelope(Start);
        await AppendAsync(fixture, message);
        await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token);
        await fixture.OpenStore().MarkSentAsync([message.MessageId], Token);

        await fixture.OpenStore().MarkFailedAsync(message.MessageId, "Late failure of an expired lease.", Start, Token);

        Assert.Empty(await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token));
        Assert.Equal(new OutboxBacklog(0, 0, null), await fixture.OpenStore().GetBacklogAsync(Token));
    }

    [Fact]
    public async Task Stores_every_field_of_the_envelope()
    {
        await using var fixture = await CreateFixtureAsync(_time);
        var message = Envelope(Start.AddMilliseconds(123)) with
        {
            Headers = new Dictionary<string, string>
            {
                ["traceparent"] = "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01",
                ["tenant-id"] = TestTenants.Acme
            },
            PartitionKey = "account-1",
        };
        var withoutKey = Envelope(Start.AddSeconds(1));
        await AppendAsync(fixture, message, withoutKey);

        var leased = await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token);

        var stored = leased[0].Envelope;
        Assert.Equal(
            (message.MessageId, message.Type, message.Source, message.OccurredAt, message.PartitionKey),
            (stored.MessageId, stored.Type, stored.Source, stored.OccurredAt, stored.PartitionKey));
        Assert.Equal(message.Body.ToArray(), stored.Body.ToArray());
        Assert.Equal(
            message.Headers.OrderBy(h => h.Key, StringComparer.Ordinal),
            stored.Headers.OrderBy(h => h.Key, StringComparer.Ordinal));
        Assert.Null(leased[1].Envelope.PartitionKey);
        Assert.Empty(leased[1].Envelope.Headers);
    }

    [Fact]
    public async Task Reports_pending_and_dead_lettered_counts_and_the_oldest_pending_time()
    {
        await using var fixture = await CreateFixtureAsync(_time);
        var sent = Envelope(Start);
        var dead = Envelope(Start.AddSeconds(1));
        var pending = Envelope(Start.AddSeconds(2));
        var leasedPending = Envelope(Start.AddSeconds(3));
        await AppendAsync(fixture, sent, dead, pending, leasedPending);
        await fixture.OpenStore().MarkSentAsync([sent.MessageId], Token);
        await fixture.OpenStore().MarkFailedAsync(dead.MessageId, "poison", retryAt: null, Token);
        await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token);

        var backlog = await fixture.OpenStore().GetBacklogAsync(Token);

        Assert.Equal(new OutboxBacklog(2, 1, pending.OccurredAt), backlog);
    }

    [Fact]
    public async Task Keeps_a_postponed_message_until_its_time_without_counting_an_attempt()
    {
        await using var fixture = await CreateFixtureAsync(_time);
        var postponed = Envelope(Start);
        var dead = Envelope(Start);
        await AppendAsync(fixture, postponed, dead);
        await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token);
        await fixture.OpenStore().MarkFailedAsync(dead.MessageId, "poison", retryAt: null, Token);

        await fixture.OpenStore().PostponeAsync([postponed.MessageId, dead.MessageId], Start.AddMinutes(1), Token);

        _time.Advance(TimeSpan.FromSeconds(59));
        Assert.Empty(await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token));
        _time.Advance(TimeSpan.FromSeconds(1));
        var leased = Assert.Single(await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token));
        Assert.Equal((postponed.MessageId, 0), (leased.Envelope.MessageId, leased.FailedAttempts));
    }

    [Fact]
    public async Task Reports_an_empty_backlog()
    {
        await using var fixture = await CreateFixtureAsync(_time);

        Assert.Equal(new OutboxBacklog(0, 0, null), await fixture.OpenStore().GetBacklogAsync(Token));
    }

    private static async Task AppendAsync(IOutboxStoreFixture fixture, params MessageEnvelope[] envelopes)
    {
        var store = fixture.OpenStore();
        foreach (var envelope in envelopes)
        {
            store.Append(envelope);
        }

        await fixture.CommitAsync(store);
    }

    private static MessageEnvelope Envelope(DateTimeOffset occurredAt) => new()
    {
        MessageId = Guid.CreateVersion7(occurredAt),
        Type = "contract.happened.v1",
        Source = "contract",
        OccurredAt = occurredAt,
        Body = """{"text":"hello","sequence":1}"""u8.ToArray(),
    };
}
