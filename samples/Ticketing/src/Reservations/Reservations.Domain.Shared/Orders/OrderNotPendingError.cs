using Moderato.Results;

namespace Reservations.Domain.Shared.Orders;

/// <summary>Only a pending order changes its discount or checks out (422).</summary>
/// <param name="State">The order's state.</param>
public sealed record OrderNotPendingError(OrderState State) : DomainError("orders.not-pending");
