using Catalog.Application.Contracts.Performances.Queries;
using Catalog.Application.Contracts;
using Catalog.Application.Performances;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;

namespace Catalog.Api.Performances;

public sealed class FindPerformancesEndpoint : IEndpoint
{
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
