using Moderato.Results;

namespace Reservations.Domain.Shared.Orders;

/// <summary>Why RemoveDiscountCode fails.</summary>
public union RemoveDiscountCodeError(OrderNotFoundError, OrderNotPendingError, ConcurrencyConflictError);
