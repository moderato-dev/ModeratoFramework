using Moderato.Results;

namespace Reservations.Domain.Shared.DiscountCodes;

/// <summary>Why DeactivateDiscountCode fails.</summary>
public union DeactivateDiscountCodeError(DiscountCodeNotFoundError, ConcurrencyConflictError);
