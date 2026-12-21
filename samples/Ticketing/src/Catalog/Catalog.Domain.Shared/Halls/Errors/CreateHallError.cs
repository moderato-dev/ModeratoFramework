namespace Catalog.Domain.Shared.Halls.Errors;

/// <summary>Why CreateHall fails.</summary>
public union CreateHallError(HallErrors.InvalidName, HallErrors.InvalidLayout, HallErrors.CapacityExceeded)
{
    /// <summary>Widening: a new layout error fails the build here until it is added above.</summary>
    /// <param name="error">The layout error.</param>
    public static implicit operator CreateHallError(HallLayoutError error) => error switch
    {
        HallErrors.InvalidLayout e => e,
        HallErrors.CapacityExceeded e => e,
    };
}
