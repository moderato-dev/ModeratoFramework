using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Orders.Jobs;

public sealed record CancelOrderArgs(OrderId OrderId, CancellationReason Reason);
