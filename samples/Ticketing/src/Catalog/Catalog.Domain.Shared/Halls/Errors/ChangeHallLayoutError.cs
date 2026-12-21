using Moderato.Results;

namespace Catalog.Domain.Shared.Halls.Errors;

public union ChangeHallLayoutError(
    HallErrors.NotFound,
    StaleVersionError,
    HallErrors.InvalidLayout,
    HallErrors.CapacityExceeded,
    HallErrors.HasFuturePerformances,
    ConcurrencyConflictError)
{
    public static implicit operator ChangeHallLayoutError(HallLayoutError error) => error switch
    {
        HallErrors.InvalidLayout e => e,
        HallErrors.CapacityExceeded e => e,
    };
}
