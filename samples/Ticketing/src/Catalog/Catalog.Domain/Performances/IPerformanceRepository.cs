using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using Moderato.Results;

namespace Catalog.Domain.Performances;

/// <summary>Performances in and out, whole; plus the questions the rules need about a hall's schedule.</summary>
public interface IPerformanceRepository
{
    /// <summary>The performance, or <see langword="null"/> when the caller's tenant has none with this ID.</summary>
    /// <param name="performanceId">The performance.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The performance or <see langword="null"/>.</returns>
    Task<Performance?> GetAsync(PerformanceId performanceId, CancellationToken cancellationToken);

    /// <summary>
    /// Stores a new or changed performance, guarded by its version, with the integration events of its domain events.
    /// </summary>
    /// <param name="performance">The performance.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>Success, or a conflict when it changed since it was loaded.</returns>
    Task<Result<ConcurrencyConflictError>> SaveAsync(Performance performance, CancellationToken cancellationToken);

    /// <summary>
    /// The hall's drafts and performances on sale that could clash with <paramref name="times"/> (within the
    /// turnaround).
    /// </summary>
    /// <param name="hallId">The hall.</param>
    /// <param name="times">The times to check.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The slots.</returns>
    Task<IReadOnlyList<ScheduledSlot>> GetHallScheduleAsync(
        HallId hallId,
        PerformanceTimes times,
        CancellationToken cancellationToken);

    /// <summary>The hall's drafts and performances on sale that have not ended at <paramref name="now"/>.</summary>
    /// <param name="hallId">The hall.</param>
    /// <param name="now">Now.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The count.</returns>
    Task<int> CountUpcomingInHallAsync(HallId hallId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Performances on sale that ended before <paramref name="now"/>, oldest end first.</summary>
    /// <param name="now">Now.</param>
    /// <param name="maximum">At most this many.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>Their IDs.</returns>
    Task<IReadOnlyList<PerformanceId>> ListEndedOnSaleAsync(
        DateTimeOffset now,
        int maximum,
        CancellationToken cancellationToken);
}
