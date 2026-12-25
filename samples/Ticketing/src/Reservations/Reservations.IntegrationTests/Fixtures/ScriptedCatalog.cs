using System.Collections.Concurrent;
using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Results;

namespace Reservations.IntegrationTests.Fixtures;

public sealed class ScriptedCatalog
{
    private readonly ConcurrentDictionary<PerformanceId, ScriptedPerformance> _performances = new();

    public void Add(ScriptedPerformance performance)
    {
        ArgumentNullException.ThrowIfNull(performance);
        _performances[performance.PerformanceId] = performance;
    }

    public ScriptedPerformance Change(PerformanceId performanceId, PerformanceState state) =>
        _performances[performanceId] = _performances[performanceId] with { State = state };

    internal ScriptedPerformance? Find(PerformanceId performanceId, string? tenant) =>
        _performances.TryGetValue(performanceId, out var performance) && performance.Tenant == tenant
            ? performance
            : null;
}

public sealed record ScriptedPerformance(
    PerformanceId PerformanceId,
    string Tenant,
    string Title,
    PerformanceState State,
    IReadOnlyList<PerformancePrice> Prices
);

public sealed class ScriptedCatalogPerformances(
    ScriptedCatalog catalog,
    ITenantContext tenant
) : ICatalogPerformances
{
    public Task<Result<PerformancePriceList, PerformanceErrors.NotFound>> GetPriceListAsync(
        PerformanceId performanceId,
        CancellationToken cancellationToken) =>
        Task.FromResult<Result<PerformancePriceList, PerformanceErrors.NotFound>>(
            Find(performanceId) is { } performance
                ? new PerformancePriceList(performanceId, performance.State, performance.Prices)
                : new PerformanceErrors.NotFound(performanceId));

    public Task<IReadOnlyDictionary<PerformanceId, string>> GetTitlesAsync(
        IReadOnlyCollection<PerformanceId> performanceIds,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<PerformanceId, string>>(
            performanceIds.Select(Find).OfType<ScriptedPerformance>().ToDictionary(p => p.PerformanceId, p => p.Title));

    private ScriptedPerformance? Find(PerformanceId performanceId) =>
        catalog.Find(performanceId, tenant.TenantId?.ToString());
}
