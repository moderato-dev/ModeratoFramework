namespace Catalog.Domain.Shared.Halls;

/// <summary>Why a layout is refused: its shape, or too many seats.</summary>
public union HallLayoutError(InvalidHallLayoutError, HallCapacityExceededError);
