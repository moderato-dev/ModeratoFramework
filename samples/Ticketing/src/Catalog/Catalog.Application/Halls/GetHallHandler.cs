using Catalog.Application.Contracts.Halls;
using Catalog.Domain.Halls;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Halls.Errors;
using Moderato.Results;

namespace Catalog.Application.Halls;

public sealed class GetHallHandler(
    IHallRepository halls
)
{
    public async Task<Result<HallResponse, HallErrors.NotFound>> HandleAsync(
        HallId hallId,
        CancellationToken cancellationToken)
    {
        var hall = await halls.GetAsync(hallId, cancellationToken);
        if (hall is null)
            return new HallErrors.NotFound(hallId);

        return hall.ToResponse();
    }
}
