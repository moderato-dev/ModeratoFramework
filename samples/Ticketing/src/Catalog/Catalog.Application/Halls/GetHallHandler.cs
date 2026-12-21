using Catalog.Application.Contracts.Halls;
using Catalog.Domain.Halls;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Halls.Errors;
using Moderato.Results;

namespace Catalog.Application.Halls;

/// <summary>GetHall: the hall with its layout and version.</summary>
/// <param name="halls">The halls.</param>
public sealed class GetHallHandler(
    IHallRepository halls
)
{
    /// <summary>Reads the hall.</summary>
    /// <param name="hallId">The hall.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The hall, or not found (also for another tenant's hall).</returns>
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
