namespace Catalog.Domain.Shared.Halls.Errors;

public union CreateHallError(HallErrors.InvalidName, HallErrors.InvalidLayout, HallErrors.CapacityExceeded);
