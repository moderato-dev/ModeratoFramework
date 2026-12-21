using Moderato.Results;

namespace Reservations.Domain.Shared.DiscountCodes.Errors;

public union DeactivateDiscountCodeError(DiscountCodeErrors.NotFound, ConcurrencyConflictError);
