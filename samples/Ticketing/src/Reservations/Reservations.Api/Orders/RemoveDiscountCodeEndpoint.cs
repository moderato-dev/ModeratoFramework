using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Reservations.Application.Contracts;
using Reservations.Application.Orders;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Api.Orders;

public sealed class RemoveDiscountCodeEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapDelete("/orders/{orderId}/discount-code",
            async (
                [FromRoute] OrderId orderId,
                [FromServices] RemoveDiscountCodeHandler handler,
                CancellationToken cancellationToken) =>
                await handler.HandleAsync(new RemoveDiscountCodeCommand(orderId), cancellationToken).ToNoContent())
           .WithName("RemoveDiscountCode")
           .WithSummary("Removes the discount code from a pending order; the group discount stays automatic.")
           .RequireAnyPermission(ReservationsPermissions.OrdersPlace, ReservationsPermissions.OrdersManage)
           .Audited(
               "audit.orders.discount-code-removed",
               (OrderId orderId) => new() { ["orderId"] = orderId.ToString() })
           .Produces(StatusCodes.Status204NoContent)
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
}
