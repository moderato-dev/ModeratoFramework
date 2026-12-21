using Moderato.Results;

namespace Reservations.Domain.Shared.Orders.Errors;

/// <summary>Why RemoveDiscountCode fails.</summary>
public union RemoveDiscountCodeError(OrderNotFoundError, OrderNotPendingError, ConcurrencyConflictError);
