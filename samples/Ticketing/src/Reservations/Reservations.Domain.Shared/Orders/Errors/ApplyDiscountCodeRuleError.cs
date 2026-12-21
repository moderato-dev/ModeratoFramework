using Reservations.Domain.Shared.DiscountCodes.Errors;

namespace Reservations.Domain.Shared.Orders.Errors;

public union ApplyDiscountCodeRuleError(
    OrderErrors.NotPending,
    OrderErrors.HoldExpired,
    DiscountCodeErrors.NotApplicable);
