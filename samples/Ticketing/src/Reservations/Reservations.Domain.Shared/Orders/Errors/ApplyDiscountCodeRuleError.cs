using Reservations.Domain.Shared.DiscountCodes.Errors;

namespace Reservations.Domain.Shared.Orders.Errors;

/// <summary>The rules of applying a discount code to an order.</summary>
public union ApplyDiscountCodeRuleError(
    OrderErrors.NotPending,
    OrderErrors.HoldExpired,
    DiscountCodeErrors.NotApplicable);
