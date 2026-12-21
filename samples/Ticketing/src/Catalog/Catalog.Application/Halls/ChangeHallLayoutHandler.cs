using Catalog.Application.Contracts.Halls;
using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Halls.Errors;
using Moderato.Results;

namespace Catalog.Application.Halls;

/// <summary>
/// ChangeHallLayout: the version the caller saw, the new layout, the hall's upcoming performances; then save.
/// </summary>
/// <param name="halls">The halls.</param>
/// <param name="performances">The performances (to count the hall's upcoming ones).</param>
/// <param name="time">The clock.</param>
public sealed class ChangeHallLayoutHandler(
    IHallRepository halls,
    IPerformanceRepository performances,
    TimeProvider time
)
{
    /// <summary>Runs the use case.</summary>
    /// <param name="hallId">The hall.</param>
    /// <param name="request">The new layout.</param>
    /// <param name="expectedVersion">The version from <c>If-Match</c>.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>The changed hall, or why it was refused.</returns>
    public async Task<Result<HallResponse, ChangeHallLayoutError>> HandleAsync(
        HallId hallId, ChangeHallLayoutRequest request, long expectedVersion, CancellationToken cancellationToken)
    {
        var hall = await halls.GetAsync(hallId, cancellationToken);
        if (hall is null)
            return (ChangeHallLayoutError)new HallErrors.NotFound(hallId);

        if (hall.Version != expectedVersion)
            return (ChangeHallLayoutError)new StaleVersionError(expectedVersion, hall.Version);

        var layout = HallLayout.Create(request.Zones.ToZones());
        if (layout.IsFailure)
            return (ChangeHallLayoutError)layout.Error;

        var upcoming = await performances.CountUpcomingInHallAsync(hallId, time.GetUtcNow(), cancellationToken);
        var changed = hall.ChangeLayout(layout.Value, upcoming);
        if (changed.IsFailure)
            return (ChangeHallLayoutError)changed.Error;

        var saved = await halls.SaveAsync(hall, cancellationToken);
        if (saved.IsFailure)
            return (ChangeHallLayoutError)saved.Error;

        return hall.ToResponse();
    }
}
