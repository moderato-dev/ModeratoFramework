using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Application.Contracts;
using Reservations.Application.Orders;

namespace Reservations.Api.Orders;

public sealed class GetOrderSettingsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/settings/orders",
            async (
                [FromServices] GetOrderSettingsHandler handler,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(new GetOrderSettingsQuery(), cancellationToken)))
           .WithName("GetOrderSettings")
           .WithSummary("Reads the order settings that apply to this tenant.")
           .RequireAuthorization(ReservationsPermissions.SettingsManageTenant)
           .Produces<OrderSettingsResponse>();
}
