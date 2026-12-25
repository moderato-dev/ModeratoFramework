using Catalog.Domain.Halls;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using Moderato.Results;

namespace Catalog.Domain.Performances;

public interface IPerformanceRepository
{
    Task<Performance?> GetAsync(PerformanceId performanceId, CancellationToken cancellationToken);
    Task<Result<ConcurrencyConflictError>> SaveAsync(Performance performance, CancellationToken cancellationToken);

    Task<Result<ConcurrencyConflictError>> SaveScheduledAsync(
        Performance performance,
        Hall hall,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ScheduledSlot>> GetHallScheduleAsync(
        HallId hallId,
        PerformanceTimes times,
        CancellationToken cancellationToken);

    Task<int> CountUpcomingInHallAsync(HallId hallId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<IReadOnlyList<PerformanceId>> ListEndedOnSaleAsync(
        DateTimeOffset now,
        int maximum,
        CancellationToken cancellationToken);
}
