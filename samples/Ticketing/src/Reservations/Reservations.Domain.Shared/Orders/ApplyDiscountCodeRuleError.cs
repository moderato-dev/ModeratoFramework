using Reservations.Domain.Shared.DiscountCodes;

namespace Reservations.Domain.Shared.Orders;

/// <summary>The rules of applying a discount code to an order.</summary>
public union ApplyDiscountCodeRuleError(OrderNotPendingError, HoldExpiredError, DiscountCodeNotApplicableError);
