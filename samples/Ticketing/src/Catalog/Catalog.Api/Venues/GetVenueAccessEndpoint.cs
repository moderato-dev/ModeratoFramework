using Catalog.Application.Contracts.Venues.Responses;
using Catalog.Application.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.Units;
using Moderato.Units.Abstractions;

namespace Catalog.Api.Venues;

public sealed class GetVenueAccessEndpoint : IEndpoint
{
    // For the admin area: a venue admin has the right on their venue only, which their permissions do not tell.
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/venues/access",
            async ([FromServices] IUnitContext unitContext, [FromServices] IUnitAccess access,
                   CancellationToken cancellationToken) =>
            {
                var visible = await access.GetAsync(CatalogPermissions.VenuesManage, cancellationToken);
                var canManage = unitContext.Path is { } path
                    ? visible.Contains(path.Units[^1].Value)
                    : visible.IsEverywhere;
                return TypedResults.Ok(new VenueAccessResponse { CanManage = canManage });
            })
           .WithName("GetVenueAccess")
           .WithSummary("Whether the caller manages the venue of the address.")
           .RequireAuthorization()
           .Produces<VenueAccessResponse>();
}
