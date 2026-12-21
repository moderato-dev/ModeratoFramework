namespace Moderato.EntityFrameworkCore.Outbox;

/// <summary>
/// One outbox message (table <c>OutboxMessages</c>). Deleted once sent; <see cref="RetryAt"/> <see langword="null"/> =
/// dead letter.
/// </summary>
internal sealed class OutboxMessageRow
{
    /// <summary>
    /// Append order (HiLo sequence, assigned on append): the tie-breaker after <see cref="OccurredAt"/>.
    /// </summary>
    public long Sequence { get; set; }

    public Guid MessageId { get; set; }

    public string Type { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;

    public DateTimeOffset OccurredAt { get; set; }

    public byte[] Body { get; set; } = [];

    /// <summary>The envelope headers as a JSON object.</summary>
    public string Headers { get; set; } = "{}";

    public string? PartitionKey { get; set; }

    public int FailedAttempts { get; set; }

    public string? LastError { get; set; }

    /// <summary>
    /// Leased from this time on; set to the append time, then by each failure. <see langword="null"/> = dead-lettered.
    /// </summary>
    public DateTimeOffset? RetryAt { get; set; }

    /// <summary>Invisible to other relays until this time.</summary>
    public DateTimeOffset? LeasedUntil { get; set; }
}

/// <summary>One handled delivery (table <c>InboxMessages</c>): the consumer's idempotency record.</summary>
internal sealed class InboxMessageRow
{
    public string Subscription { get; set; } = string.Empty;

    public Guid MessageId { get; set; }

    public DateTimeOffset ProcessedAt { get; set; }
}
