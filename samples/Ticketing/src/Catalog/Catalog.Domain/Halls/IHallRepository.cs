using Catalog.Domain.Shared.Halls;
using Moderato.Results;

namespace Catalog.Domain.Halls;

/// <summary>Halls in and out, whole.</summary>
public interface IHallRepository
{
    /// <summary>The hall, or <see langword="null"/> when the caller's tenant has none with this ID.</summary>
    /// <param name="hallId">The hall.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The hall or <see langword="null"/>.</returns>
    Task<Hall?> GetAsync(HallId hallId, CancellationToken cancellationToken);

    /// <summary>Stores a new or changed hall, guarded by its version.</summary>
    /// <param name="hall">The hall.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>Success, or a conflict when it changed since it was loaded.</returns>
    Task<Result<ConcurrencyConflictError>> SaveAsync(Hall hall, CancellationToken cancellationToken);
}
