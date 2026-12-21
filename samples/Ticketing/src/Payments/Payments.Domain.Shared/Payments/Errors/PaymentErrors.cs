using Moderato.Results;

namespace Payments.Domain.Shared.Payments.Errors;

/// <summary>The errors of a payment.</summary>
public static partial class PaymentErrors
{
    /// <summary>
    /// A checkout Payments does not start a payment for: the order is unknown, no longer awaits payment, or its amount
    /// or currency differ from the checkout (the subscriber rejects the message to the dead letters).
    /// </summary>
    /// <param name="OrderId">The order.</param>
    public sealed record OrderNotPayable(OrderId OrderId) : StateConflictError("payments.order-not-payable");

    /// <summary>No such payment for the caller: another customer's or tenant's payment does not exist either.</summary>
    public sealed record NotFound() : NotFoundError("payments.not-found");

    /// <summary>Only a succeeded payment can be refunded.</summary>
    /// <param name="State">The payment's state.</param>
    public sealed record NotRefundable(PaymentState State) : StateConflictError("payments.not-refundable");
}
