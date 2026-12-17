using Reservations.Application.Contracts;
using Reservations.Application.Orders.CancelOrder;
using Reservations.Domain.Shared.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Context;

namespace Reservations.Api.Orders.CancelOrder;

/// <summary><c>POST /api/reservations/orders/{orderId}/cancel</c>: cancels an unpaid order and releases its seats (idempotent).</summary>
public sealed class CancelOrderEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/orders/{orderId}/cancel", HandleAsync)
           .WithName("CancelOrder")
           .WithSummary("Cancels a pending or checked-out order (its customer or the back office) and releases its seats.")
           .RequireAnyPermission(ReservationsPermissions.OrdersPlace, ReservationsPermissions.OrdersManage)
           .Audited("audit.orders.cancelled", (OrderId orderId) => new() { ["orderId"] = orderId.ToString() })
           .Produces(StatusCodes.Status204NoContent)
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);

    private static async Task<IResult> HandleAsync(
        OrderId orderId, CancelOrderHandler handler, ICurrentUser user, IAuthorizationService authorization,
        IProblemFactory problems, HttpContext context, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(orderId, await OrderCallers.ManagerAsync(user, context.User, authorization), cancellationToken)).Match(
            () => TypedResults.NoContent(),
            error => problems.From(error));
}
