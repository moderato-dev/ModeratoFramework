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
            return new PerformanceErrors.NotFound(performanceId);

        if (performance.Version != readVersion)
            return new ConcurrencyConflictError();

        var title = PerformanceTitle.Create(patched.Title);
        if (title.IsFailure)
            return title.Failure;

        if (title.Value != performance.Title)
        {
            var retitled = performance.Retitle(title.Value);
            if (retitled.IsFailure)
                return retitled.Failure;
        }

        var times = PerformanceTimes.Create(patched.StartsAt, patched.EndsAt);
        if (times.IsFailure)
            return times.Failure;

        if (times.Value != performance.Times)
        {
            var moved = await RescheduleAsync(performance, times.Value, cancellationToken);
            if (moved.IsFailure)
                return moved.Failure;
        }

        var saved = await performances.SaveAsync(performance, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return performance.ToResponse();
    }

    private async Task<Result<ReschedulePerformanceRuleError>> RescheduleAsync(
        Performance performance,
        PerformanceTimes times,
        CancellationToken cancellationToken)
    {
        // before its schedule: the version of the hall guards the schedule
        var hall = await halls.GetAsync(performance.HallId, cancellationToken) ?? throw new InvalidOperationException(
            $"Performance {performance.Id} has no hall {performance.HallId}.");
        var schedule = await performances.GetHallScheduleAsync(hall.Id, times, cancellationToken);
        return performance.Reschedule(times, hall, schedule, time);
    }
}
