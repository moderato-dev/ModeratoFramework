using Reservations.Application.Contracts;
using Reservations.Application.Contracts.Orders;
using Reservations.Application.Orders.GetOrder;
using Reservations.Domain.Shared.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Context;

namespace Reservations.Api.Orders.GetOrder;

/// <summary><c>GET|HEAD /reservations/orders/{orderId}</c>: the order for its customer or the back office (others: 404); ETag = version.</summary>
public sealed class GetOrderEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/orders/{orderId}", HandleAsync)
           .WithName("GetOrder")
           .WithSummary("Reads an order with its lines, discount and totals: its customer's, or any for the back office; ETag = version.")
           .RequireAnyPermission(ReservationsPermissions.OrdersPlace, ReservationsPermissions.OrdersManage, ReservationsPermissions.Read)
           .Produces<OrderResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);

    private static async Task<IResult> HandleAsync(
        OrderId orderId, GetOrderHandler handler, ICurrentUser user, IAuthorizationService authorization, IProblemFactory problems,
        HttpContext context, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(orderId, await OrderCallers.ReaderAsync(user, context.User, authorization), cancellationToken)).Match(
            ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
            error => problems.Create(error, StatusCodes.Status404NotFound));
}
