using Moderato.Results;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Seatings;

/// <summary>Seatings in and out, whole; plus the list the price-level job walks.</summary>
public interface ISeatingRepository
{
    /// <summary>
    /// The seating of the performance, or <see langword="null"/> when the caller's tenant sells none.
    /// </summary>
    /// <param name="performanceId">The performance.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The seating or <see langword="null"/>.</returns>
    Task<Seating?> GetAsync(PerformanceId performanceId, CancellationToken cancellationToken);

    /// <summary>Stores a new or changed seating, guarded by its version.</summary>
    /// <param name="seating">The seating.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>Success, or a conflict when it changed since it was loaded (a concurrent hold).</returns>
    Task<Result<ConcurrencyConflictError>> SaveAsync(Seating seating, CancellationToken cancellationToken);

    /// <summary>The performances still selling at <paramref name="now"/> (open, not started), by start.</summary>
    /// <param name="now">Now.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>Their IDs.</returns>
    Task<IReadOnlyList<PerformanceId>> ListSellingAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
