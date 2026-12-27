using Catalog.Application.Contracts.Performances.Requests;
using Catalog.Application.Contracts.Performances.Responses;
using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Halls.Errors;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Contracts;
using Moderato.Results;

namespace Catalog.Application.Performances;

public sealed class SchedulePerformanceHandler(
    IHallRepository halls,
    IPerformanceRepository performances,
    TimeProvider time
) : ICommandHandler<SchedulePerformanceRequest, Result<SchedulePerformanceResponse, SchedulePerformanceError>>
{
    public async Task<Result<SchedulePerformanceResponse, SchedulePerformanceError>> HandleAsync(
        SchedulePerformanceRequest command,
        CancellationToken cancellationToken)
    {
        var title = PerformanceTitle.Create(command.Title);
        if (title.IsFailure)
            return title.Failure;

        var times = PerformanceTimes.Create(command.StartsAt, command.EndsAt);
        if (times.IsFailure)
            return times.Failure;

        var hall = await halls.GetAsync(command.HallId, cancellationToken);
        if (hall is null)
            return new HallErrors.Unknown(command.HallId);

        var schedule = await performances.GetHallScheduleAsync(hall.Id, times.Value, cancellationToken);
        var scheduled = Performance.Schedule(hall, title.Value, times.Value, schedule, time);
        if (scheduled.IsFailure)
            return scheduled.Failure;

        var saved = await performances.SaveAsync(scheduled.Value, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return new SchedulePerformanceResponse { PerformanceId = scheduled.Value.Id };
    }
}
