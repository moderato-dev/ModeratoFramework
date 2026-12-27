using Moderato.Results;

namespace Reservations.Domain.Shared.Orders.Errors;

public union RequestCheckoutError(
    OrderErrors.NotFound,
    OrderErrors.InvalidBuyer,
    OrderErrors.NotPending,
    OrderErrors.HoldExpired,
    ConcurrencyConflictError);
