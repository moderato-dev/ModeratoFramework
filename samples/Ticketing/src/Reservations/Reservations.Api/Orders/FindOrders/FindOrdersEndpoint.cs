using Reservations.Application.Contracts.Orders;
using Reservations.Application.Orders.FindOrders;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Contracts;

namespace Reservations.Api.Orders.FindOrders;

/// <summary><c>QUERY /reservations/orders</c> (JSON body): a page of orders by performance, state, customer and placing time (back office).</summary>
public sealed class FindOrdersEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/orders", HandleAsync)
           .WithName("FindOrders")
           .WithSummary("Finds orders by performance, state, customer and placing time, newest first, then ID.")
           .RequireAuthorization(ReservationsPolicies.ReadOrders)
           .ProducesValidationProblem();

    private static async Task<Ok<PagedResult<OrderListItem>>> HandleAsync(
        FindOrdersQuery query, FindOrdersHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
}
