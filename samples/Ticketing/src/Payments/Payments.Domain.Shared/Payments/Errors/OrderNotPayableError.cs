using Moderato.Results;

namespace Payments.Domain.Shared.Payments.Errors;

/// <summary>
/// A checkout Payments does not start a payment for: the order is unknown, no longer awaits payment, or its amount or currency
/// differ from the checkout (the subscriber rejects the message to the dead letters).
/// </summary>
/// <param name="OrderId">The order.</param>
public sealed record OrderNotPayableError(OrderId OrderId) : StateConflictError("payments.order-not-payable");
