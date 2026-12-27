using Moderato.Results;

namespace Moderato.Messaging;

/// <summary>The result of <see cref="IMessagePump.DeliverAsync"/>; an exception is the third case (retry).</summary>
[MustUse]
public readonly record struct DeliveryResult
{
    private DeliveryResult(DeliveryStatus status, string? reason)
    {
        Status = status;
        Reason = reason;
    }

    /// <summary>Handled.</summary>
    public static DeliveryResult Handled { get; } = new(DeliveryStatus.Handled, null);

    /// <summary>Skipped: already handled before.</summary>
    public static DeliveryResult Duplicate { get; } = new(DeliveryStatus.Duplicate, null);

    /// <summary>No handler for this subscription and message type.</summary>
    public static DeliveryResult NoHandler { get; } = new(
        DeliveryStatus.NoHandler,
        "No handler for this subscription and message type.");

    /// <summary>What happened.</summary>
    public DeliveryStatus Status { get; }

    /// <summary>Why the message must be dead-lettered; <see langword="null"/> when handled or a duplicate.</summary>
    public string? Reason { get; }

    /// <summary>Rejected for good: dead-letter with <paramref name="reason"/>.</summary>
    /// <param name="reason">Why; stored with the dead letter. No personal data.</param>
    /// <returns>The result.</returns>
    public static DeliveryResult Rejected(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new(DeliveryStatus.Rejected, reason);
    }
}
