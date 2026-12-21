using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Results;

namespace Catalog.Application.Performances;

/// <summary>
/// ChangePerformance (JSON Patch): the endpoint applies the patch to <see cref="GetPatchModelAsync"/>; this applies the
/// patched title and times through the domain. The version read with the patch model guards the save (409).
/// </summary>
/// <param name="performances">The performances.</param>
/// <param name="time">The clock.</param>
public sealed class ChangePerformanceHandler(
    IPerformanceRepository performances,
    TimeProvider time
)
{
    /// <summary>The current patchable values.</summary>
    /// <param name="performanceId">The performance.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The values and their version, or not found.</returns>
    public async Task<Result<PerformancePatchModel, PerformanceErrors.NotFound>> GetPatchModelAsync(
        PerformanceId performanceId, CancellationToken cancellationToken)
    {
        var performance = await performances.GetAsync(performanceId, cancellationToken);
        if (performance is null)
            return new PerformanceErrors.NotFound(performanceId);

        return new PerformancePatchModel(
            new PerformancePatch {
                Title = performance.Title.Value,
                StartsAt = performance.Times.Start,
                EndsAt = performance.Times.End
            },
            performance.Version);
    }

    /// <summary>Applies the patched values.</summary>
    /// <param name="performanceId">The performance.</param>
    /// <param name="patched">The patched values.</param>
    /// <param name="readVersion">The version the patch model was read at.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>The changed performance, or why it was refused.</returns>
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

        if (times.Value != performance.Times)
        {
            var schedule = await performances.GetHallScheduleAsync(performance.HallId, times.Value, cancellationToken);
            var moved = performance.Reschedule(times.Value, schedule, time);
            if (moved.IsFailure)
                return (ChangePerformanceError)moved.Error;
        }

        var saved = await performances.SaveAsync(performance, cancellationToken);
        if (saved.IsFailure)
            return (ChangePerformanceError)saved.Error;

        return performance.ToResponse();
    }
}
