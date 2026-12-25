using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Results;

namespace Catalog.Application.Performances;

public sealed class ChangePerformanceHandler(
    IPerformanceRepository performances,
    IHallRepository halls,
    TimeProvider time
)
{
    public async Task<Result<PerformancePatchModel, PerformanceErrors.NotFound>> GetPatchModelAsync(
        PerformanceId performanceId, CancellationToken cancellationToken)
    {
        var performance = await performances.GetAsync(performanceId, cancellationToken);
        if (performance is null)
            return new PerformanceErrors.NotFound(performanceId);

        return new PerformancePatchModel(performance.ToPatch(), performance.Version);
    }

    public async Task<Result<PerformanceResponse, ChangePerformanceError>> HandleAsync(
        PerformanceId performanceId, PerformancePatch patched, long readVersion, CancellationToken cancellationToken)
    {
        var performance = await performances.GetAsync(performanceId, cancellationToken);
        if (performance is null)
            return (ChangePerformanceError)new PerformanceErrors.NotFound(performanceId);

        if (performance.Version != readVersion)
            return (ChangePerformanceError)new ConcurrencyConflictError();

        var title = PerformanceTitle.Create(patched.Title);
        if (title.IsFailure)
            return (ChangePerformanceError)title.Error;

        if (title.Value != performance.Title)
        {
            var retitled = performance.Retitle(title.Value);
            if (retitled.IsFailure)
                return (ChangePerformanceError)retitled.Error;
        }

        var times = PerformanceTimes.Create(patched.StartsAt, patched.EndsAt);
        if (times.IsFailure)
            return (ChangePerformanceError)times.Error;

        if (times.Value == performance.Times)
        {
            var saved = await performances.SaveAsync(performance, cancellationToken);
            if (saved.IsFailure)
                return (ChangePerformanceError)saved.Error;

            return performance.ToResponse();
        }

        // before its schedule: the version of the hall guards the schedule
        var hall = await halls.GetAsync(performance.HallId, cancellationToken) ?? throw new InvalidOperationException(
            $"Performance {performanceId} has no hall {performance.HallId}.");
        var schedule = await performances.GetHallScheduleAsync(hall.Id, times.Value, cancellationToken);
        var moved = performance.Reschedule(times.Value, schedule, time);
        if (moved.IsFailure)
            return (ChangePerformanceError)moved.Error;

        var rescheduled = await performances.SaveScheduledAsync(performance, hall, cancellationToken);
        if (rescheduled.IsFailure)
            return (ChangePerformanceError)rescheduled.Error;

        return performance.ToResponse();
    }
}
