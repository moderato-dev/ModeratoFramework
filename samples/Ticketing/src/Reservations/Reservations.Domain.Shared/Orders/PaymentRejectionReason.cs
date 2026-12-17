using System.Text.Json.Serialization;

namespace Reservations.Domain.Shared.Orders;

/// <summary>Why a payment was not accepted for an order: Payments refunds it.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PaymentRejectionReason>))]
public enum PaymentRejectionReason
{
    /// <summary>The order was paid by another payment.</summary>
    AlreadyPaid,

    /// <summary>The order was cancelled.</summary>
    OrderCancelled,

    /// <summary>The hold lapsed before the payment.</summary>
    OrderExpired,

    /// <summary>The order was refunded.</summary>
    OrderRefunded,

    /// <summary>The buyer never checked out.</summary>
    NotCheckedOut,

    /// <summary>The amount is not the order's total.</summary>
    AmountMismatch,
}
