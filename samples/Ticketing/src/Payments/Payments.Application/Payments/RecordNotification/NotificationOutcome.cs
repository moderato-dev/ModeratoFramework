namespace Payments.Application.Payments.RecordNotification;

/// <summary>What a PSP notification did. Every outcome is acknowledged to the PSP (200): retrying would not change it.</summary>
public enum NotificationOutcome
{
    /// <summary>Applied: the payment changed (succeeded or failed).</summary>
    Applied,

    /// <summary>Recorded, but the payment was past it (a failure after a success): nothing changed.</summary>
    Ignored,

    /// <summary>This notification (event ID) was applied before.</summary>
    Duplicate,

    /// <summary>No such payment in the merchant account's tenant.</summary>
    UnknownPayment,
}
