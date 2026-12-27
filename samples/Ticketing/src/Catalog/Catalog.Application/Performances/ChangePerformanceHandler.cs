using Catalog.Application.Contracts.Performances.Requests;
using Catalog.Application.Contracts.Performances.Responses;
using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;

namespace Catalog.Application.Performances;

public sealed record ChangePerformanceCommand(
    PerformanceId PerformanceId,
    PerformancePatch Patched,
    long ReadVersion
);

public sealed class ChangePerformanceHandler(
    IPerformanceRepository performances,
    IHallRepository halls,
    TimeProvider time,
    IAuditScopeFactory audits
) : ICommandHandler<ChangePerformanceCommand, Result<PerformanceResponse, ChangePerformanceError>>
{
    public async Task<Result<PerformanceResponse, ChangePerformanceError>> HandleAsync(
        ChangePerformanceCommand command,
        CancellationToken cancellationToken)
    {
        var performance = await performances.GetAsync(command.PerformanceId, cancellationToken);
        if (performance is null)
            return new PerformanceErrors.NotFound(command.PerformanceId);

        if (performance.Version != command.ReadVersion)
            return new ConcurrencyConflictError();

        var title = PerformanceTitle.Create(command.Patched.Title);
        if (title.IsFailure)
            return title.Failure;

        if (title.Value != performance.Title)
        {
            var retitled = performance.Retitle(title.Value);
            if (retitled.IsFailure)
                return retitled.Failure;
        }

        var times = PerformanceTimes.Create(command.Patched.StartsAt, command.Patched.EndsAt);
        if (times.IsFailure)
            return times.Failure;

        if (times.Value != performance.Times)
        {
            var moved = await RescheduleAsync(performance, times.Value, cancellationToken);
            if (moved.IsFailure)
                return moved.Failure;
        }

        using var audit = audits.Begin("audit.performances.changed", ("title", performance.Title.Value));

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
