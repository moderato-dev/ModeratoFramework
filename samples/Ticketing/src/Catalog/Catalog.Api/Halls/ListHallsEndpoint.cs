using Catalog.Application.Contracts.Halls.Queries;
using Catalog.Application.Contracts;
using Catalog.Application.Halls;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;

namespace Catalog.Api.Halls;

public sealed class ListHallsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/halls",
            async (
                [AsParameters] ListHallsQuery query,
                [FromServices] ListHallsHandler handler,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(query, cancellationToken)))
           .WithName("ListHalls")
           .WithSummary("Lists the halls, sorted by name or capacity, then ID; optional name search.")
           .RequireAuthorization(CatalogPermissions.Read)
           .ProducesValidationProblem();
}
