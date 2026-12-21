namespace Reservations.Domain.Shared.DiscountCodes.Errors;

public union CreateDiscountCodeError(DiscountCodeErrors.Invalid, DiscountCodeErrors.NotAvailable);
