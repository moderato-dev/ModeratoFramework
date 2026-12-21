using Moderato.Results;

namespace Reservations.Domain.Shared.Orders.Errors;

/// <summary>Why CancelOrder fails.</summary>
public union CancelOrderError(OrderNotFoundError, OrderNotCancellableError, ConcurrencyConflictError);
