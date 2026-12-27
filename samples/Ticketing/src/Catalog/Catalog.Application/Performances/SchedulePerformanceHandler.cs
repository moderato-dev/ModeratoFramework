using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Halls.Errors;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Results;

namespace Catalog.Application.Performances;

public sealed class SchedulePerformanceHandler(
    IHallRepository halls,
    IPerformanceRepository performances,
    TimeProvider time
)
{
    public async Task<Result<SchedulePerformanceResponse, SchedulePerformanceError>> HandleAsync(
        SchedulePerformanceRequest request, CancellationToken cancellationToken)
    {
        var title = PerformanceTitle.Create(request.Title);
        if (title.IsFailure)
            return title.Failure;

        var times = PerformanceTimes.Create(request.StartsAt, request.EndsAt);
        if (times.IsFailure)
            return times.Failure;

        var hall = await halls.GetAsync(request.HallId, cancellationToken);
        if (hall is null)
            return new HallErrors.Unknown(request.HallId);

        var schedule = await performances.GetHallScheduleAsync(hall.Id, times.Value, cancellationToken);
        var scheduled = Performance.Schedule(hall, title.Value, times.Value, schedule, time);
        if (scheduled.IsFailure)
            return scheduled.Failure;

        var saved = await performances.SaveScheduledAsync(scheduled.Value, hall, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return new SchedulePerformanceResponse { PerformanceId = scheduled.Value.Id };
    }
}
