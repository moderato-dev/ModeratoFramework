using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Orders;

public sealed record FailedPayment(OrderId OrderId, Guid PaymentId, string Reason);
