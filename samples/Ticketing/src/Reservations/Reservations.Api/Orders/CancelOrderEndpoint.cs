using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Reservations.Application.Contracts;
using Reservations.Application.Orders;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Api.Orders;

/// <summary>
/// <c>POST /api/reservations/orders/{orderId}/cancel</c>: cancels an unpaid order and releases its seats (idempotent).
/// </summary>
public sealed class CancelOrderEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/orders/{orderId}/cancel",
            async (
                [FromRoute] OrderId orderId,
                [FromServices] CancelOrderHandler handler,
                CancellationToken cancellationToken) =>
                await handler.HandleAsync(orderId, cancellationToken).ToNoContent())
           .WithName("CancelOrder")
           .WithSummary(
               "Cancels a pending or checked-out order (its customer or the back office) and releases its seats.")
           .RequireAnyPermission(ReservationsPermissions.OrdersPlace, ReservationsPermissions.OrdersManage)
           .Audited("audit.orders.cancelled", (OrderId orderId) => new() { ["orderId"] = orderId.ToString() })
           .Produces(StatusCodes.Status204NoContent)
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
}
