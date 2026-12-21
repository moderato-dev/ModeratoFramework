using Moderato.Results;

namespace Reservations.Domain.Shared.DiscountCodes.Errors;

/// <summary>Why DeactivateDiscountCode fails.</summary>
public union DeactivateDiscountCodeError(DiscountCodeErrors.NotFound, ConcurrencyConflictError);
