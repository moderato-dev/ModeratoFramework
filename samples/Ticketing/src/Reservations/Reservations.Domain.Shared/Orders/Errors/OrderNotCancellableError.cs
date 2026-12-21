using Moderato.Results;

namespace Reservations.Domain.Shared.Orders.Errors;

/// <summary>The order cannot be cancelled in its state: paid, expired or refunded.</summary>
/// <param name="State">The order's state.</param>
public sealed record OrderNotCancellableError(OrderState State) : StateConflictError("orders.not-cancellable");
