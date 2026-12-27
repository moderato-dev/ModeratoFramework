using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Reservations.Application.Contracts.Orders.Queries;
using Reservations.Application.Contracts;
using Reservations.Application.Orders;

namespace Reservations.Api.Orders;

public sealed class FindOrdersEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/orders",
            async (
                [FromBody] FindOrdersQuery query,
                [FromServices] FindOrdersHandler handler,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(query, cancellationToken)))
           .WithName("FindOrders")
           .WithSummary(
               "Finds orders by performance, state, customer and placing time, newest first, then ID. Customers get "
               + "their own orders only.")
           .RequireAnyPermission(
               ReservationsPermissions.OrdersPlace,
               ReservationsPermissions.OrdersManage,
               ReservationsPermissions.Read)
           .ProducesValidationProblem();
}
