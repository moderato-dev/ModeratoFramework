using Catalog.Domain.Shared.Halls.Errors;
using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

public union SchedulePerformanceError(
    PerformanceErrors.InvalidTitle,
    PerformanceErrors.InvalidTimes,
    HallErrors.Unknown,
    PerformanceErrors.StartNotInFuture,
    PerformanceErrors.Overlaps,
    ConcurrencyConflictError);
