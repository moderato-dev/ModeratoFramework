using Moderato.Results;

namespace Catalog.Domain.Shared.Halls.Errors;

public union ChangeHallLayoutError(
    HallErrors.NotFound,
    StaleVersionError,
    HallErrors.InvalidLayout,
    HallErrors.CapacityExceeded,
    HallErrors.HasFuturePerformances,
    ConcurrencyConflictError);
