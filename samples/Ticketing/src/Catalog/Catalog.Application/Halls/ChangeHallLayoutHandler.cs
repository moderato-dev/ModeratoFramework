using Catalog.Application.Contracts.Halls;
using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Halls.Errors;
using Moderato.Results;

namespace Catalog.Application.Halls;

public sealed class ChangeHallLayoutHandler(
    IHallRepository halls,
    IPerformanceRepository performances,
    TimeProvider time
)
{
    public async Task<Result<HallResponse, ChangeHallLayoutError>> HandleAsync(
        HallId hallId, ChangeHallLayoutRequest request, long expectedVersion, CancellationToken cancellationToken)
    {
        var hall = await halls.GetAsync(hallId, cancellationToken);
        if (hall is null)
            return new HallErrors.NotFound(hallId);

        if (hall.Version != expectedVersion)
            return new StaleVersionError(expectedVersion, hall.Version);

        var layout = HallLayout.Create(request.Zones.ToZones());
        if (layout.IsFailure)
            return layout.Failure;

        var upcoming = await performances.CountUpcomingInHallAsync(hallId, time.GetUtcNow(), cancellationToken);
        var changed = hall.ChangeLayout(layout.Value, upcoming);
        if (changed.IsFailure)
            return changed.Failure;

        var saved = await halls.SaveAsync(hall, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return hall.ToResponse();
    }
}
