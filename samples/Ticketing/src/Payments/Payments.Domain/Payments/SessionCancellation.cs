namespace Payments.Domain.Payments;

/// <summary>The PSP's answer to cancelling a session.</summary>
public enum SessionCancellation
{
    /// <summary>Cancelled: the buyer can no longer pay.</summary>
    Cancelled,

    /// <summary>The buyer already paid or was declined: the notification tells which.</summary>
    AlreadyCompleted,
}
