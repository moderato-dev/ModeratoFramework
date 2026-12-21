using Moderato.Results;

namespace Reservations.Domain.Shared.Orders.Errors;

public union CancelOrderError(OrderErrors.NotFound, OrderErrors.NotCancellable, ConcurrencyConflictError);
