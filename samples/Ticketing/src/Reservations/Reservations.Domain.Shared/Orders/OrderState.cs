using System.Text.Json.Serialization;

namespace Reservations.Domain.Shared.Orders;

/// <summary>
/// Where an order is: Pending (seats held) → AwaitingPayment (checkout) → Paid; final: Cancelled, Expired, Refunded.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<OrderState>))]
public enum OrderState
{
    /// <summary>Seats held; discounts can change.</summary>
    Pending,

    /// <summary>The buyer asked to pay; the amount is fixed.</summary>
    AwaitingPayment,

    /// <summary>Paid: the seats are sold.</summary>
    Paid,

    /// <summary>Cancelled (by the customer, the back office, a failed payment or a cancelled performance).</summary>
    Cancelled,

    /// <summary>The hold lapsed before payment.</summary>
    Expired,

    /// <summary>Paid and refunded (by Payments, later).</summary>
    Refunded,
}
