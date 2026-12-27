namespace Moderato.Messaging.InProcess;

/// <summary>The state of an <see cref="InMemoryOutboxEntry"/>.</summary>
public enum OutboxEntryState
{
    /// <summary>Waiting to be sent (also while leased or waiting for its retry time).</summary>
    Pending,

    /// <summary>Confirmed by the transport.</summary>
    Sent,

    /// <summary>Failed for good; never leased again.</summary>
    DeadLettered,
}
