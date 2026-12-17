namespace Payments.Domain.Payments;

/// <summary>What a PSP notification reports.</summary>
public enum ProviderNotificationKind
{
    /// <summary>The buyer paid.</summary>
    Succeeded,

    /// <summary>The payment was declined or failed.</summary>
    Failed,
}
