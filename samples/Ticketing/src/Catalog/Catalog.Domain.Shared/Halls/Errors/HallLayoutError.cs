namespace Catalog.Domain.Shared.Halls.Errors;

public union HallLayoutError(HallErrors.InvalidLayout, HallErrors.CapacityExceeded);
