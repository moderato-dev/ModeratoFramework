namespace Reservations.Domain.Shared.Orders.Errors;

public union CheckoutRuleError(OrderErrors.NotPending, OrderErrors.HoldExpired);
