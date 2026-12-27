using Moderato.Results;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Seatings;

public interface ISeatingRepository
{
    Task<Seating?> GetAsync(PerformanceId performanceId, CancellationToken cancellationToken);
    Task<Result<ConcurrencyConflictError>> SaveAsync(Seating seating, CancellationToken cancellationToken);
    Task<IReadOnlyList<PerformanceId>> ListSellingAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
