using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Performances;
using Catalog.Application.Performances;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;

namespace Catalog.Api.Performances;

/// <summary>
/// <c>QUERY /api/catalog/performances</c> (JSON body): a page of performances by hall, state and start range.
/// </summary>
public sealed class FindPerformancesEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/performances",
            async (
                [FromBody] FindPerformancesQuery query,
                [FromServices] FindPerformancesHandler handler,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(query, cancellationToken)))
           .WithName("FindPerformances")
           .WithSummary("Finds performances by hall, state and start range, by start, then ID.")
           .RequireAuthorization(CatalogPermissions.Read)
           .ProducesValidationProblem();
}
