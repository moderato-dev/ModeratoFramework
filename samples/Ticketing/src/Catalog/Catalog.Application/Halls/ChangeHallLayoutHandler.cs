using Catalog.Application.Contracts.Halls.Requests;
using Catalog.Application.Contracts.Halls.Responses;
using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Halls.Errors;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;

namespace Catalog.Application.Halls;

public sealed record ChangeHallLayoutCommand(HallId HallId, ChangeHallLayoutRequest Request, long ExpectedVersion);

public sealed class ChangeHallLayoutHandler(
    IHallRepository halls,
    IPerformanceRepository performances,
    TimeProvider time,
    IAuditScopeFactory audits
) : ICommandHandler<ChangeHallLayoutCommand, Result<HallResponse, ChangeHallLayoutError>>
{
    public async Task<Result<HallResponse, ChangeHallLayoutError>> HandleAsync(
        ChangeHallLayoutCommand command,
        CancellationToken cancellationToken)
    {
        var hall = await halls.GetAsync(command.HallId, cancellationToken);
        if (hall is null)
            return new HallErrors.NotFound(command.HallId);

        if (hall.Version != command.ExpectedVersion)
            return new StaleVersionError(command.ExpectedVersion, hall.Version);

        var layout = HallLayout.Create(command.Request.Zones.ToZones());
        if (layout.IsFailure)
            return layout.Failure;

        var upcoming = await performances.CountUpcomingInHallAsync(command.HallId, time.GetUtcNow(), cancellationToken);
        var changed = hall.ChangeLayout(layout.Value, upcoming);
        if (changed.IsFailure)
            return changed.Failure;

        using var audit = audits.Begin(
            "audit.halls.layout-changed",
            ("hallName", hall.Name.Value),
            ("zones", hall.Layout.Zones.Count));

        var saved = await halls.SaveAsync(hall, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return hall.ToResponse();
    }
}
