using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Halls;
using Catalog.Application.Halls.ListHalls;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Contracts;

namespace Catalog.Api.Halls.ListHalls;

/// <summary><c>GET /api/catalog/halls?search=&amp;page=1&amp;pageSize=25</c>: a page of halls by name.</summary>
public sealed class ListHallsEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/halls", HandleAsync)
           .WithName("ListHalls")
           .WithSummary("Lists the halls by name, then ID; optional name search.")
           .RequireAuthorization(CatalogPermissions.Read)
           .ProducesValidationProblem();

    private static async Task<Ok<PagedResult<HallListItem>>> HandleAsync(
        [AsParameters] ListHallsQuery query, ListHallsHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
}
