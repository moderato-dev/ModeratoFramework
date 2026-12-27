using System.Collections.Concurrent;
using Catalog.Application.Contracts.Performances.Queries;
using Catalog.Application.Contracts.Performances.Responses;
using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Contracts;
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

public sealed class ScriptedPriceLists(
    ScriptedCatalog catalog,
    ITenantContext tenant
) : IQueryHandler<GetPriceListQuery, Result<PerformancePriceList, PerformanceErrors.NotFound>>
{
    public Task<Result<PerformancePriceList, PerformanceErrors.NotFound>> HandleAsync(
        GetPriceListQuery query,
        CancellationToken cancellationToken) =>
        Task.FromResult<Result<PerformancePriceList, PerformanceErrors.NotFound>>(
            catalog.Find(query.PerformanceId, tenant.TenantId?.ToString()) is { } performance
                ? new PerformancePriceList(query.PerformanceId, performance.State, performance.Prices)
                : new PerformanceErrors.NotFound(query.PerformanceId));
}

public sealed class ScriptedTitles(
    ScriptedCatalog catalog,
    ITenantContext tenant
) : IQueryHandler<GetTitlesQuery, IReadOnlyDictionary<PerformanceId, string>>
{
    public Task<IReadOnlyDictionary<PerformanceId, string>> HandleAsync(
        GetTitlesQuery query,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<PerformanceId, string>>(query.PerformanceIds
            .Select(id => catalog.Find(id, tenant.TenantId?.ToString()))
            .OfType<ScriptedPerformance>()
            .ToDictionary(performance => performance.PerformanceId, performance => performance.Title));
}

public static class ScriptedCatalogRegistration
{
    public static IServiceCollection AddScriptedCatalog(this IServiceCollection services, ScriptedCatalog catalog) =>
        services
            .AddSingleton(catalog)
            .AddScoped<
                IQueryHandler<GetPriceListQuery, Result<PerformancePriceList, PerformanceErrors.NotFound>>,
                ScriptedPriceLists>()
            .AddScoped<IQueryHandler<GetTitlesQuery, IReadOnlyDictionary<PerformanceId, string>>, ScriptedTitles>();
}
