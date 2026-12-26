namespace Moderato.Messaging;

/// <summary>What <see cref="IMessagePump.DeliverAsync"/> did with a message.</summary>
public enum DeliveryStatus
{
    /// <summary><c>default(DeliveryResult)</c>: no result.</summary>
    None,

    /// <summary>The handler handled it; complete the message.</summary>
    Handled,

    /// <summary>The inbox already has it: skipped; complete the message.</summary>
    Duplicate,

    /// <summary>
    /// The subscription is unknown or does not take this message type (topology drift): dead-letter it.
    /// </summary>
    NoHandler,

    /// <summary>Never succeeds (handler rejected it, body unreadable): dead-letter it with the reason.</summary>
    Rejected,
}
