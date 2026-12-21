using Moderato.Results;

namespace Reservations.Domain.Shared.Orders.Errors;

public union RemoveDiscountCodeError(OrderErrors.NotFound, OrderErrors.NotPending, ConcurrencyConflictError);
