using Moderato.Results;

namespace Reservations.Domain.Shared.Orders.Errors;

/// <summary>Only a pending order changes its discount or checks out.</summary>
/// <param name="State">The order's state.</param>
public sealed record OrderNotPendingError(OrderState State) : StateConflictError("orders.not-pending");
