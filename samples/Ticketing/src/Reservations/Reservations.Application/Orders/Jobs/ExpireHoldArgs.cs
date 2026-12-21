using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Orders.Jobs;

/// <summary>Arguments of <see cref="ExpireHoldJob"/>.</summary>
/// <param name="OrderId">The order whose hold lapses.</param>
public sealed record ExpireHoldArgs(OrderId OrderId);
