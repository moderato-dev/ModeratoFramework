using Moderato.Results;

namespace Reservations.Domain.Shared.Orders;

/// <summary>The order cannot be cancelled in its state (422): paid, expired or refunded.</summary>
/// <param name="State">The order's state.</param>
public sealed record OrderNotCancellableError(OrderState State) : DomainError("orders.not-cancellable");
