namespace Catalog.Domain.Shared.Halls.Errors;

public union CreateHallError(HallErrors.InvalidName, HallErrors.InvalidLayout, HallErrors.CapacityExceeded)
{
    public static implicit operator CreateHallError(HallLayoutError error) => error switch
    {
        HallErrors.InvalidLayout e => e,
        HallErrors.CapacityExceeded e => e,
    };
}
