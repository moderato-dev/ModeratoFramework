using Catalog.Domain.Shared.Halls;
using Moderato.Results;

namespace Catalog.Domain.Halls;

public interface IHallRepository
{
    Task<Hall?> GetAsync(HallId hallId, CancellationToken cancellationToken);
    Task<Result<ConcurrencyConflictError>> SaveAsync(Hall hall, CancellationToken cancellationToken);
}
