using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Orders.Jobs;

/// <summary>
/// Arguments of <see cref="CancelOrderJob"/>: IDs and facts only (stored as JSON while pending: add properties, never
/// rename).
/// </summary>
/// <param name="OrderId">The order.</param>
/// <param name="Reason">Why it is cancelled.</param>
public sealed record CancelOrderArgs(OrderId OrderId, CancellationReason Reason);
