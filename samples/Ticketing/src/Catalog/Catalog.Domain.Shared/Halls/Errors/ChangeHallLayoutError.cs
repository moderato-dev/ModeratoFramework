using Moderato.Results;

namespace Catalog.Domain.Shared.Halls.Errors;

/// <summary>Why ChangeHallLayout fails.</summary>
public union ChangeHallLayoutError(
    HallErrors.NotFound,
    StaleVersionError,
    HallErrors.InvalidLayout,
    HallErrors.CapacityExceeded,
    HallErrors.HasFuturePerformances,
    ConcurrencyConflictError)
{
    /// <summary>Widening: a new layout error fails the build here until it is added above.</summary>
    /// <param name="error">The layout error.</param>
    public static implicit operator ChangeHallLayoutError(HallLayoutError error) => error switch
    {
        HallErrors.InvalidLayout e => e,
        HallErrors.CapacityExceeded e => e,
    };
}
