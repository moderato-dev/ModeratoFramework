using Catalog.Application.Contracts.Halls.Responses;
using Catalog.Domain.Halls;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Halls.Errors;
using Moderato.Contracts;
using Moderato.Results;

namespace Catalog.Application.Halls;

public sealed record GetHallQuery(HallId HallId) : IQuery<Result<HallResponse, HallErrors.NotFound>>;

public sealed class GetHallHandler(
    IHallRepository halls
) : IQueryHandler<GetHallQuery, Result<HallResponse, HallErrors.NotFound>>
{
    public async Task<Result<HallResponse, HallErrors.NotFound>> HandleAsync(
        GetHallQuery query,
        CancellationToken cancellationToken)
    {
        var hall = await halls.GetAsync(query.HallId, cancellationToken);
        if (hall is null)
            return new HallErrors.NotFound(query.HallId);

        return hall.ToResponse();
    }
}
