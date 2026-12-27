namespace Moderato.EntityFrameworkCore.Outbox;

internal sealed class OutboxMessageRow
{
    // The tie-breaker after OccurredAt.
    public long Sequence { get; set; }

    public Guid MessageId { get; set; }

    public string Type { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;

    public DateTimeOffset OccurredAt { get; set; }

    public byte[] Body { get; set; } = [];

    public string Headers { get; set; } = "{}";

    public string? PartitionKey { get; set; }

    public int FailedAttempts { get; set; }

    public string? LastError { get; set; }

    // Null = dead letter.
    public DateTimeOffset? RetryAt { get; set; }

    public DateTimeOffset? LeasedUntil { get; set; }
}

internal sealed class InboxMessageRow
{
    public string Subscription { get; set; } = string.Empty;

    public Guid MessageId { get; set; }

    public DateTimeOffset ProcessedAt { get; set; }
}
