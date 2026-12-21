namespace Reservations.Domain.Shared.Orders.Errors;

/// <summary>The rules of requesting checkout.</summary>
public union CheckoutRuleError(OrderNotPendingError, HoldExpiredError);
