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
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Api.Orders;

public sealed class RequestCheckoutEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/orders/{orderId}/checkout",
            async (
                [FromRoute] OrderId orderId,
                [FromBody] RequestCheckoutRequest request,
                [FromServices] RequestCheckoutHandler handler,
                CancellationToken cancellationToken) =>
                await handler.HandleAsync(
                    new RequestCheckoutCommand(orderId, request),
                    cancellationToken).ToNoContent(error => error switch
                {
                    OrderErrors.InvalidBuyer e => Problems.Validation(e, e.Reason == BuyerProblem.EmailInvalid
                        ? nameof(RequestCheckoutRequest.BuyerEmail) : nameof(RequestCheckoutRequest.BuyerName)),
                    _ => Problems.From(error),
                }))
           .WithName("RequestCheckout")
           .WithSummary(
               "Checks out a pending order with the buyer's email and name: it awaits payment until its hold lapses.")
           .RequireAnyPermission(ReservationsPermissions.OrdersPlace, ReservationsPermissions.OrdersManage)
           .Audited("audit.orders.checkout-requested", (OrderId orderId) => new() { ["orderId"] = orderId.ToString() })
           .Produces(StatusCodes.Status204NoContent)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
}
