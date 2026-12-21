using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using Catalog.Infrastructure.Database.Performances;
using Microsoft.Extensions.DependencyInjection;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Results;

namespace Catalog.IntegrationTests.Fixtures;

/// <summary>
/// The real repository, except that a save registered in <see cref="ConcurrentWrites"/> first lets "someone else"
/// retitle and save the same performance in another scope: deterministic, no timing, no parallel requests.
/// </summary>
public sealed class InterleavingPerformanceRepository(
    PerformanceRepository inner,
    ConcurrentWrites writes,
    IServiceScopeFactory scopes,
    ITenantContext tenant
) : IPerformanceRepository
{
    public Task<Performance?> GetAsync(PerformanceId performanceId, CancellationToken cancellationToken) =>
        inner.GetAsync(performanceId, cancellationToken);

    public async Task<Result<ConcurrencyConflictError>> SaveAsync(
        Performance performance,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(performance);
        if (writes.Take(performance.Id))
            await SaveConcurrentChangeAsync(performance.Id, cancellationToken);
        return await inner.SaveAsync(performance, cancellationToken);
    }

    public Task<IReadOnlyList<ScheduledSlot>> GetHallScheduleAsync(
        HallId hallId,
        PerformanceTimes times,
        CancellationToken cancellationToken) =>
        inner.GetHallScheduleAsync(hallId, times, cancellationToken);

    public Task<int> CountUpcomingInHallAsync(HallId hallId, DateTimeOffset now, CancellationToken cancellationToken) =>
        inner.CountUpcomingInHallAsync(hallId, now, cancellationToken);

    public Task<IReadOnlyList<PerformanceId>> ListEndedOnSaleAsync(
        DateTimeOffset now,
        int maximum,
        CancellationToken cancellationToken) =>
        inner.ListEndedOnSaleAsync(now, maximum, cancellationToken);

    private async Task SaveConcurrentChangeAsync(PerformanceId performanceId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(
            tenant.TenantId ?? throw new InvalidOperationException("No tenant."));
        var repository = scope.ServiceProvider.GetRequiredService<PerformanceRepository>();
        var other = await repository.GetAsync(performanceId, cancellationToken) ?? throw new InvalidOperationException(
            "Gone.");
        other.Retitle(PerformanceTitle.FromStorage($"{other.Title.Value} (changed meanwhile)")).AssertSaved();
        (await repository.SaveAsync(other, cancellationToken)).AssertSaved();
    }
}

internal static class ResultTestExtensions
{
    public static void AssertSaved<TError>(this Result<TError> result) where TError : notnull =>
        Assert.True(result.IsSuccess, result.ToString());
}
