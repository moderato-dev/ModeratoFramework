namespace Reservations.Domain.Shared.DiscountCodes.Errors;

/// <summary>Why CreateDiscountCode fails (a new code cannot conflict).</summary>
public union CreateDiscountCodeError(DiscountCodeErrors.Invalid, DiscountCodeErrors.NotAvailable);
