using Reservations.Application.Contracts;
using Reservations.Application.Contracts.Orders;
using Reservations.Application.Orders.ApplyDiscountCode;
using Reservations.Domain.Shared.DiscountCodes;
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

namespace Reservations.Api.Orders.ApplyDiscountCode;

/// <summary><c>POST /reservations/orders/{orderId}/discount-code</c>: applies a discount code to a pending order (the best single discount wins).</summary>
public sealed class ApplyDiscountCodeEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/orders/{orderId}/discount-code", HandleAsync)
           .WithName("ApplyDiscountCode")
           .WithSummary("Applies a discount code to a pending order; it replaces another code, and counts only when it beats the group discount.")
           .RequireAnyPermission(ReservationsPermissions.OrdersPlace, ReservationsPermissions.OrdersManage)
           .Audited("audit.orders.discount-code-applied", (ApplyDiscountCodeRequest request) => new() { ["code"] = request.Code })
           .Produces(StatusCodes.Status204NoContent)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> HandleAsync(
        OrderId orderId, ApplyDiscountCodeRequest request, ApplyDiscountCodeHandler handler, ICurrentUser user, IAuthorizationService authorization,
        IProblemFactory problems, HttpContext context, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(orderId, await OrderCallers.ManagerAsync(user, context.User, authorization), request, cancellationToken)).Match(
            () => TypedResults.NoContent(),
            error => error switch
            {
                OrderNotFoundError e => problems.Create(e, StatusCodes.Status404NotFound),
                UnknownDiscountCodeError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                DiscountCodeNotApplicableError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                OrderNotPendingError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                HoldExpiredError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                ConcurrencyConflictError e => problems.Create(e, StatusCodes.Status409Conflict),
            });
}
