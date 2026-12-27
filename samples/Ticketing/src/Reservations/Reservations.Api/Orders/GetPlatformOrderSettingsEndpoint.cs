using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.MultiTenancy.AspNetCore;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Application.Contracts;
using Reservations.Application.Orders;

namespace Reservations.Api.Orders;

public sealed class GetPlatformOrderSettingsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/platform/settings/orders",
            async (
                [FromServices] GetPlatformOrderSettingsHandler handler,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(new GetPlatformOrderSettingsQuery(), cancellationToken)))
           .WithName("GetPlatformOrderSettings")
           .WithSummary("Reads the default order settings of every tenant, and what a tenant may set.")
           .RequireAuthorization(ReservationsPermissions.SettingsManagePlatform)
           .SkipTenantResolution()
           .Produces<PlatformOrderSettingsResponse>();
}
