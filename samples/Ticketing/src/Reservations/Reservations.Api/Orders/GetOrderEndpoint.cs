using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Application.Contracts;
using Reservations.Application.Orders;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Api.Orders;

public sealed class GetOrderEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/orders/{orderId}",
            async ([FromRoute] OrderId orderId, [FromServices] GetOrderHandler handler,
                   HttpContext context, CancellationToken cancellationToken) =>
                await handler.HandleAsync(new GetOrderQuery(orderId), cancellationToken)
                    .ToResult(ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("GetOrder")
           .WithSummary(
               "Reads an order with its lines, discount and totals: its customer's, or any for the back office; ETag = "
               + "version.")
           .RequireAnyPermission(
               ReservationsPermissions.OrdersPlace,
               ReservationsPermissions.OrdersManage,
               ReservationsPermissions.Read)
           .Produces<OrderResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
