using Moderato.Results;
using Reservations.Domain.Shared.DiscountCodes.Errors;

namespace Reservations.Domain.Shared.Orders.Errors;

public union ApplyDiscountCodeError(
    OrderErrors.NotFound,
    DiscountCodeErrors.Unknown,
    OrderErrors.NotPending,
    OrderErrors.HoldExpired,
    DiscountCodeErrors.NotApplicable,
    ConcurrencyConflictError);
