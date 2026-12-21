using Moderato.Results;

namespace Reservations.Domain.Shared.Orders.Errors;

/// <summary>Why RemoveDiscountCode fails.</summary>
public union RemoveDiscountCodeError(OrderErrors.NotFound, OrderErrors.NotPending, ConcurrencyConflictError);
