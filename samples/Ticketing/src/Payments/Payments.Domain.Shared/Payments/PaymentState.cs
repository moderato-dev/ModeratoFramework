using System.Text.Json.Serialization;

namespace Payments.Domain.Shared.Payments;

/// <summary>Where a payment is: Pending → Succeeded | Failed | Cancelled; Succeeded → Refunded.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PaymentState>))]
public enum PaymentState
{
    /// <summary>Created; the buyer pays at the PSP.</summary>
    Pending,

    /// <summary>The PSP reports the money received.</summary>
    Succeeded,

    /// <summary>The PSP reports the payment declined or failed.</summary>
    Failed,

    /// <summary>Cancelled at the PSP before it was paid (the order expired or was cancelled).</summary>
    Cancelled,

    /// <summary>Succeeded, then refunded.</summary>
    Refunded,
}
