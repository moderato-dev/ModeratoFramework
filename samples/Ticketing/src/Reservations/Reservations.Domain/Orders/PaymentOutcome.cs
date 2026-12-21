using Reservations.Domain.Orders.Events;
namespace Reservations.Domain.Orders;

/// <summary>What recording a successful payment did to an order.</summary>
public enum PaymentOutcome
{
    /// <summary>The order is paid by it.</summary>
    Paid,

    /// <summary>The same payment again: nothing changed.</summary>
    Duplicate,

    /// <summary>
    /// Not accepted (expired, cancelled, wrong amount, …): <see cref="OrderPaymentRejected"/> tells Payments to refund.
    /// </summary>
    Rejected,
}
