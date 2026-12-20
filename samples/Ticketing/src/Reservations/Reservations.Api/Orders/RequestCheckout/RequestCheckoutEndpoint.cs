using Reservations.Application.Contracts;
using Reservations.Application.Contracts.Orders;
using Reservations.Application.Orders.RequestCheckout;
using Reservations.Domain.Shared.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Context;

namespace Reservations.Api.Orders.RequestCheckout;

/// <summary><c>POST /api/reservations/orders/{orderId}/checkout</c>: fixes the amount and asks Payments to start a payment (idempotent for the same buyer).</summary>
public sealed class RequestCheckoutEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/orders/{orderId}/checkout",
            async ([FromRoute] OrderId orderId, [FromBody] RequestCheckoutRequest request, [FromServices] RequestCheckoutHandler handler, [FromServices] ICurrentUser user,
                   [FromServices] IAuthorizationService authorization, HttpContext context, CancellationToken cancellationToken) =>
                await handler.HandleAsync(orderId, await OrderCallers.ManagerAsync(user, context.User, authorization), request, cancellationToken).ToNoContent(error => error switch
                {
                    InvalidBuyerError e => Problems.Validation(e, e.Reason == BuyerProblem.EmailInvalid
                        ? nameof(RequestCheckoutRequest.BuyerEmail) : nameof(RequestCheckoutRequest.BuyerName)),
                    _ => Problems.From(error),
                })))
           .WithName("RequestCheckout")
           .WithSummary("Checks out a pending order with the buyer's email and name: it awaits payment until its hold lapses.")
           .RequireAnyPermission(ReservationsPermissions.OrdersPlace, ReservationsPermissions.OrdersManage)
           .Audited("audit.orders.checkout-requested", (OrderId orderId) => new() { ["orderId"] = orderId.ToString() })
           .Produces(StatusCodes.Status204NoContent)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
}
