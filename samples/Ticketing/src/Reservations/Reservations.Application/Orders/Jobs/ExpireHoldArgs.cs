using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Orders.Jobs;

public sealed record ExpireHoldArgs(OrderId OrderId);
