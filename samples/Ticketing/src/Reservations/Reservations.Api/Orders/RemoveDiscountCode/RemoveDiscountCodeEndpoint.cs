using Reservations.Application.Contracts;
using Reservations.Application.Orders.RemoveDiscountCode;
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

namespace Reservations.Api.Orders.RemoveDiscountCode;

/// <summary><c>DELETE /reservations/orders/{orderId}/discount-code</c>: removes the code from a pending order (idempotent).</summary>
public sealed class RemoveDiscountCodeEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapDelete("/orders/{orderId}/discount-code", HandleAsync)
           .WithName("RemoveDiscountCode")
           .WithSummary("Removes the discount code from a pending order; the group discount stays automatic.")
           .RequireAnyPermission(ReservationsPermissions.OrdersPlace, ReservationsPermissions.OrdersManage)
           .Audited("audit.orders.discount-code-removed", (OrderId orderId) => new() { ["orderId"] = orderId.ToString() })
           .Produces(StatusCodes.Status204NoContent)
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> HandleAsync(
        OrderId orderId, RemoveDiscountCodeHandler handler, ICurrentUser user, IAuthorizationService authorization,
        IProblemFactory problems, HttpContext context, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(orderId, await OrderCallers.ManagerAsync(user, context.User, authorization), cancellationToken)).Match(
            () => TypedResults.NoContent(),
            error => error switch
            {
                OrderNotFoundError e => problems.Create(e, StatusCodes.Status404NotFound),
                OrderNotPendingError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                ConcurrencyConflictError e => problems.Create(e, StatusCodes.Status409Conflict),
            });
}
