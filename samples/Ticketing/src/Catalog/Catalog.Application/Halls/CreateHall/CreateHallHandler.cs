using Catalog.Application.Contracts.Halls;
using Catalog.Domain.Halls;
using Catalog.Domain.Shared.Halls;
using Moderato.Results;

namespace Catalog.Application.Halls.CreateHall;

/// <summary>CreateHall: checks the name and layout at the edge, creates the hall, saves it.</summary>
/// <param name="halls">The halls.</param>
/// <param name="time">The clock.</param>
public sealed class CreateHallHandler(IHallRepository halls, TimeProvider time)
{
    /// <summary>Runs the use case.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>The new hall's ID, or why it was refused.</returns>
    public async Task<Result<CreateHallResponse, CreateHallError>> HandleAsync(CreateHallRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var name = HallName.Create(request.Name);
        if (name.IsFailure) return (CreateHallError)name.Error;
        var layout = HallLayout.Create(HallMapping.ToZones(request.Zones));
        if (layout.IsFailure) return (CreateHallError)layout.Error;

        var hall = Hall.Create(name.Value, layout.Value, time);
        var saved = await halls.SaveAsync(hall, cancellationToken);
        return saved.IsFailure
            ? throw new InvalidOperationException("A new hall cannot conflict: its ID is new.")
            : new CreateHallResponse { HallId = hall.Id };
    }
}
