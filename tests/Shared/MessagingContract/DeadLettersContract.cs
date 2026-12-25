using Microsoft.Extensions.Time.Testing;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging.Contract;

/// <summary>A store with dead letters under test, over one shared database (or memory).</summary>
public interface IDeadLettersFixture : IOutboxStoreFixture
{
    /// <summary>The dead letters port in a new unit of work: like a separate request.</summary>
    IDeadLetters OpenDeadLetters();
}

/// <summary>
/// What every <see cref="IDeadLetters"/> must do. Derive and create the fixture over the given
/// <see cref="FakeTimeProvider"/> in <see cref="CreateFixtureAsync"/>; the dead letters are made through the outbox
/// store of the same fixture (a message that failed for good).
/// </summary>
public abstract class DeadLettersContract
{
    private static readonly DateTimeOffset Start = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Lease = TimeSpan.FromSeconds(30);

    private readonly FakeTimeProvider _time = new(Start);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Creates an empty fixture over <paramref name="time"/>.</summary>
    /// <param name="time">The clock of leases and retry times.</param>
    /// <returns>The fixture.</returns>
    protected abstract Task<IDeadLettersFixture> CreateFixtureAsync(FakeTimeProvider time);

    [Fact]
    public async Task Lists_type_time_error_attempts_source_and_tenant_of_dead_messages_only()
    {
        await using var fixture = await CreateFixtureAsync(_time);
        var dead = await KillAsync(fixture, "tenant-1", "boom");
        var alive = Envelope("tenant-1");
        await AppendAsync(fixture, alive);

        var entry = Assert.Single(await fixture.OpenDeadLetters().ListAsync(10, Token));

        Assert.Equal(dead.MessageId.ToString("D"), entry.Id);
        Assert.Equal("contract.happened.v1", entry.Type);
        Assert.Equal("boom", entry.Error);
        Assert.Equal(1, entry.Attempts);
        Assert.Equal("contract", entry.Source);
        Assert.Equal("tenant-1", entry.TenantId);
        Assert.InRange(entry.At, Start.AddMinutes(-1), Start.AddMinutes(1));
    }

    [Fact]
    public async Task Gives_the_content_in_a_separate_call()
    {
        await using var fixture = await CreateFixtureAsync(_time);
        var dead = await KillAsync(fixture, null, "boom");

        var content = await fixture.OpenDeadLetters().GetContentAsync(dead.MessageId.ToString("D"), Token);

        Assert.Equal("""{"text":"hello","sequence":1}""", content?.Body);
        Assert.Null(await fixture.OpenDeadLetters().GetContentAsync(Guid.NewGuid().ToString("D"), Token));
    }

    [Fact]
    public async Task Replays_a_dead_message_from_the_start()
    {
        await using var fixture = await CreateFixtureAsync(_time);
        var dead = await KillAsync(fixture, "tenant-1", "boom");

        Assert.True(await fixture.OpenDeadLetters().ReplayAsync(dead.MessageId.ToString("D"), Token));

        Assert.Empty(await fixture.OpenDeadLetters().ListAsync(10, Token));
        var leased = Assert.Single(await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token));
        Assert.Equal(dead.MessageId, leased.Envelope.MessageId);
        Assert.Equal(0, leased.FailedAttempts);
        Assert.Equal("tenant-1", leased.Envelope.Headers["tenant-id"]);
    }

    [Fact]
    public async Task Handles_a_replay_once_when_two_administrators_replay_at_the_same_moment()
    {
        await using var fixture = await CreateFixtureAsync(_time);
        var dead = await KillAsync(fixture, null, "boom");
        var id = dead.MessageId.ToString("D");
        var first = fixture.OpenDeadLetters();
        var second = fixture.OpenDeadLetters();

        var results = await Task.WhenAll(first.ReplayAsync(id, Token), second.ReplayAsync(id, Token));

        Assert.Single(results, replayed => replayed);
        Assert.Single(await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token));
    }

    [Fact]
    public async Task Discards_a_dead_message_once()
    {
        await using var fixture = await CreateFixtureAsync(_time);
        var dead = await KillAsync(fixture, null, "boom");
        var id = dead.MessageId.ToString("D");

        Assert.True(await fixture.OpenDeadLetters().DiscardAsync(id, Token));
        Assert.False(await fixture.OpenDeadLetters().DiscardAsync(id, Token));

        Assert.Empty(await fixture.OpenDeadLetters().ListAsync(10, Token));
        Assert.Empty(await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token));
    }

    [Fact]
    public async Task Does_not_replay_or_discard_a_message_that_is_not_dead()
    {
        await using var fixture = await CreateFixtureAsync(_time);
        var alive = Envelope(null);
        await AppendAsync(fixture, alive);
        var id = alive.MessageId.ToString("D");

        Assert.False(await fixture.OpenDeadLetters().ReplayAsync(id, Token));
        Assert.False(await fixture.OpenDeadLetters().DiscardAsync(id, Token));
        Assert.False(await fixture.OpenDeadLetters().ReplayAsync("not-an-id", Token));
        Assert.Single(await fixture.OpenStore().LeaseBatchAsync(10, Lease, Token));
    }

    private async Task<MessageEnvelope> KillAsync(IDeadLettersFixture fixture, string? tenantId, string error)
    {
        var envelope = Envelope(tenantId);
        await AppendAsync(fixture, envelope);
        var store = fixture.OpenStore();
        Assert.Single(await store.LeaseBatchAsync(10, Lease, Token));
        await store.MarkFailedAsync(envelope.MessageId, error, null, Token);
        return envelope;
    }

    private static async Task AppendAsync(IOutboxStoreFixture fixture, MessageEnvelope envelope)
    {
        var store = fixture.OpenStore();
        store.Append(envelope);
        await fixture.CommitAsync(store);
    }

    private MessageEnvelope Envelope(string? tenantId) => new()
    {
        MessageId = Guid.CreateVersion7(_time.GetUtcNow()),
        Type = "contract.happened.v1",
        Source = "contract",
        OccurredAt = _time.GetUtcNow(),
        Body = """{"text":"hello","sequence":1}"""u8.ToArray(),
        Headers = tenantId is null
            ? new Dictionary<string, string>()
            : new Dictionary<string, string> { ["tenant-id"] = tenantId },
    };
}
