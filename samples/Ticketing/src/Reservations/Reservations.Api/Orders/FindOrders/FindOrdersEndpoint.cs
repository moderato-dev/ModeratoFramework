using Reservations.Application.Contracts;
using Reservations.Application.Contracts.Orders;
using Reservations.Application.Orders.FindOrders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Context;
using Moderato.Contracts;

namespace Reservations.Api.Orders.FindOrders;

/// <summary>
/// <c>QUERY /api/reservations/orders</c> (JSON body): a page of orders by performance, state, customer and placing time. The back office and
/// readers see the tenant's orders; a customer only their own (the customer filter is theirs whatever the body says).
/// </summary>
public sealed class FindOrdersEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/orders", HandleAsync)
           .WithName("FindOrders")
           .WithSummary("Finds orders by performance, state, customer and placing time, newest first, then ID. Customers get their own orders only.")
           .RequireAnyPermission(ReservationsPermissions.OrdersPlace, ReservationsPermissions.OrdersManage, ReservationsPermissions.Read)
           .ProducesValidationProblem();

    private static async Task<Ok<PagedResult<OrderListItem>>> HandleAsync(
        FindOrdersQuery query, FindOrdersHandler handler, ICurrentUser user, IAuthorizationService authorization, HttpContext context,
        CancellationToken cancellationToken)
    {
        var access = await OrderCallers.ReaderAsync(user, context.User, authorization);
        var allowed = access.CanAccessEveryOrder ? query : query with { CustomerId = user.UserId };
        return TypedResults.Ok(await handler.HandleAsync(allowed, cancellationToken));
    }
}
