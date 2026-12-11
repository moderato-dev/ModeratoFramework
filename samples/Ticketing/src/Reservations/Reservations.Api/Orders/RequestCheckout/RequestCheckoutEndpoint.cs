using Reservations.Application.Contracts;
using Reservations.Application.Contracts.Orders;
using Reservations.Application.Orders.RequestCheckout;
using Reservations.Domain.Shared.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Context;
using Moderato.Results;

namespace Reservations.Api.Orders.RequestCheckout;

/// <summary><c>POST /reservations/orders/{orderId}/checkout</c>: fixes the amount and asks Payments to start a payment (idempotent for the same buyer).</summary>
public sealed class RequestCheckoutEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/orders/{orderId}/checkout", HandleAsync)
           .WithName("RequestCheckout")
           .WithSummary("Checks out a pending order with the buyer's email and name: it awaits payment until its hold lapses.")
           .RequireAnyPermission(ReservationsPermissions.OrdersPlace, ReservationsPermissions.OrdersManage)
           .Audited("audit.orders.checkout-requested", (OrderId orderId) => new() { ["orderId"] = orderId.ToString() })
           .Produces(StatusCodes.Status204NoContent)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> HandleAsync(
        OrderId orderId, RequestCheckoutRequest request, RequestCheckoutHandler handler, ICurrentUser user, IAuthorizationService authorization,
        IProblemFactory problems, HttpContext context, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(orderId, await OrderCallers.ManagerAsync(user, context.User, authorization), request, cancellationToken)).Match(
            () => TypedResults.NoContent(),
            error => error switch
            {
                InvalidBuyerError e => problems.Validation(e, e.Reason == BuyerProblem.EmailInvalid
                    ? nameof(RequestCheckoutRequest.BuyerEmail) : nameof(RequestCheckoutRequest.BuyerName)),
                OrderNotFoundError e => problems.Create(e, StatusCodes.Status404NotFound),
                OrderNotPendingError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                HoldExpiredError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                ConcurrencyConflictError e => problems.Create(e, StatusCodes.Status409Conflict),
            });
}
