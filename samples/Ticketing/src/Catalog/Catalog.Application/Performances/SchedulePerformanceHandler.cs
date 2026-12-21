using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Halls.Errors;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Results;

namespace Catalog.Application.Performances;

/// <summary>
/// SchedulePerformance: title and times at the edge, the hall, the hall's schedule around the times; the domain decides. Race:
/// two performances scheduled at once into the same free slot can both pass (separate aggregates, no hall-wide lock); accepted
/// and documented (reliability.md, "business limit without a hard invariant").
/// </summary>
/// <param name="halls">The halls.</param>
/// <param name="performances">The performances.</param>
/// <param name="time">The clock.</param>
public sealed class SchedulePerformanceHandler(
    IHallRepository halls,
    IPerformanceRepository performances,
    TimeProvider time
)
{
    /// <summary>Runs the use case.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>The new performance's ID, or why it was refused.</returns>
    public async Task<Result<SchedulePerformanceResponse, SchedulePerformanceError>> HandleAsync(
        SchedulePerformanceRequest request, CancellationToken cancellationToken)
    {
        var title = PerformanceTitle.Create(request.Title);
        if (title.IsFailure)
            return (SchedulePerformanceError)title.Error;

        var times = PerformanceTimes.Create(request.StartsAt, request.EndsAt);
        if (times.IsFailure)
            return (SchedulePerformanceError)times.Error;

        var hall = await halls.GetAsync(request.HallId, cancellationToken);
        if (hall is null)
            return (SchedulePerformanceError)new HallErrors.Unknown(request.HallId);

        var schedule = await performances.GetHallScheduleAsync(hall.Id, times.Value, cancellationToken);
        var scheduled = Performance.Schedule(hall, title.Value, times.Value, schedule, time);
        if (scheduled.IsFailure)
            return (SchedulePerformanceError)scheduled.Error;

        var saved = await performances.SaveAsync(scheduled.Value, cancellationToken);
        return saved.IsFailure
            ? throw new InvalidOperationException("A new performance cannot conflict: its ID is new.")
            : new SchedulePerformanceResponse { PerformanceId = scheduled.Value.Id };
    }
}
