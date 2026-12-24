using System.Text.Json.Serialization;

namespace Reservations.Domain.Shared.Orders;

/// <summary>
/// Why an order was cancelled (Payments refunds a paid order cancelled for <see cref="PerformanceCancelled"/>).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<CancellationReason>))]
public enum CancellationReason
{
    /// <summary>The customer cancelled.</summary>
    ByCustomer,

    /// <summary>The back office cancelled.</summary>
    ByBackOffice,

    /// <summary>The payment failed.</summary>
    PaymentFailed,

    /// <summary>Catalog cancelled the performance.</summary>
    PerformanceCancelled,

    /// <summary>The customer lost every role in the app.</summary>
    AccessLost,
}
