using Catalog.Application.Contracts.Halls;
using Catalog.Domain.Halls;
using Catalog.Domain.Shared.Halls.Errors;
using Moderato.Results;

namespace Catalog.Application.Halls;

public sealed class CreateHallHandler(
    IHallRepository halls,
    TimeProvider time
)
{
    public async Task<Result<CreateHallResponse, CreateHallError>> HandleAsync(
        CreateHallRequest request,
        CancellationToken cancellationToken)
    {
        var name = HallName.Create(request.Name);
        if (name.IsFailure)
            return (CreateHallError)name.Error;

        var layout = HallLayout.Create(request.Zones.ToZones());
        if (layout.IsFailure)
            return (CreateHallError)layout.Error;

        var hall = Hall.Create(name.Value, layout.Value, time);
        var saved = await halls.SaveAsync(hall, cancellationToken);
        return saved.IsFailure
            ? throw new InvalidOperationException("A new hall cannot conflict: its ID is new.")
            : new CreateHallResponse { HallId = hall.Id };
    }
}
