using System.ComponentModel;
using Catalog.Application.Contracts.Performances.Queries;
using Catalog.Application.Contracts.Performances.Responses;
using Catalog.Application.Contracts;
using Catalog.Application.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.Server;
using Moderato.Contracts;
using Moderato.Results;

namespace Catalog.Api.Performances;

[McpServerToolType]
public sealed class PerformanceTools(
    FindPerformancesHandler findPerformances,
    GetPerformanceHandler getPerformance
)
{
    [McpServerTool(ReadOnly = true)]
    [Description("Finds performances by hall, state and start range, by start.")]
    [Authorize(Policy = CatalogPermissions.Read)]
    public Task<PagedResult<PerformanceListItem>> FindPerformances(
        FindPerformancesQuery query,
        CancellationToken cancellationToken) =>
        findPerformances.HandleAsync(query, cancellationToken);

    [McpServerTool(ReadOnly = true)]
    [Description("Reads a performance with its price list.")]
    [Authorize(Policy = CatalogPermissions.Read)]
    public Task<Result<PerformanceResponse, PerformanceErrors.NotFound>> GetPerformance(
        PerformanceId performanceId,
        CancellationToken cancellationToken) =>
        getPerformance.HandleAsync(new GetPerformanceQuery(performanceId), cancellationToken);
}
