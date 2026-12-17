namespace Reservations.Domain.Shared.Orders;

/// <summary>The rules of requesting checkout.</summary>
public union CheckoutRuleError(OrderNotPendingError, HoldExpiredError);
