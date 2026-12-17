using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Performances;
using Catalog.Application.Performances.FindPerformances;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Contracts;

namespace Catalog.Api.Performances.FindPerformances;

/// <summary><c>QUERY /api/catalog/performances</c> (JSON body): a page of performances by hall, state and start range.</summary>
public sealed class FindPerformancesEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/performances", HandleAsync)
           .WithName("FindPerformances")
           .WithSummary("Finds performances by hall, state and start range, by start, then ID.")
           .RequireAuthorization(CatalogPermissions.Read)
           .ProducesValidationProblem();

    private static async Task<Ok<PagedResult<PerformanceListItem>>> HandleAsync(
        FindPerformancesQuery query, FindPerformancesHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
}
