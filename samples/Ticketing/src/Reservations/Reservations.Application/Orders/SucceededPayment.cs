using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Orders;

public sealed record SucceededPayment(OrderId OrderId, Guid PaymentId, int AmountInCents);
