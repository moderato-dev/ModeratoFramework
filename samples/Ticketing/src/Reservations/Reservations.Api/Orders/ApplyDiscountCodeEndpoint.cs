using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Reservations.Application.Contracts.Orders.Requests;
using Reservations.Application.Contracts;
using Reservations.Application.Orders;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Api.Orders;

public sealed class ApplyDiscountCodeEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/orders/{orderId}/discount-code",
            async (
                [FromRoute] OrderId orderId,
                [FromBody] ApplyDiscountCodeRequest request,
                [FromServices] ApplyDiscountCodeHandler handler,
                CancellationToken cancellationToken) =>
                await handler.HandleAsync(
                    new ApplyDiscountCodeCommand(orderId, request),
                    cancellationToken).ToNoContent())
           .WithName("ApplyDiscountCode")
           .WithSummary(
               "Applies a discount code to a pending order; it replaces another code, and counts only when it beats "
               + "the group discount.")
           .RequireAnyPermission(ReservationsPermissions.OrdersPlace, ReservationsPermissions.OrdersManage)
           .Audited(
               "audit.orders.discount-code-applied",
               (ApplyDiscountCodeRequest request) => new() { ["code"] = request.Code })
           .Produces(StatusCodes.Status204NoContent)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
