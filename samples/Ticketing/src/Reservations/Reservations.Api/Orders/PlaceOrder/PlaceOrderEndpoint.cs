using Reservations.Application.Contracts;
using Reservations.Application.Contracts.Orders;
using Reservations.Application.Orders.PlaceOrder;
using Reservations.Domain.Shared.Seatings;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Idempotency;
using Moderato.AspNetCore.ProblemDetails;

namespace Reservations.Api.Orders.PlaceOrder;

/// <summary><c>POST /api/reservations/orders</c> with <c>Idempotency-Key</c>: holds seats for 15 minutes in a new order at today's prices.</summary>
public sealed class PlaceOrderEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/orders", HandleAsync)
           .WithName("PlaceOrder")
           .WithSummary("Holds up to 8 seats of a performance on sale for 15 minutes, all or nothing, in a new order priced now.")
           .RequireAuthorization(ReservationsPermissions.OrdersPlace)
           .RequireIdempotencyKey()
           .Audited("audit.orders.placed", (PlaceOrderRequest request) => new() { ["seats"] = request.Seats.Count })
           .Produces<PlaceOrderResponse>(StatusCodes.Status201Created)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> HandleAsync(
        PlaceOrderRequest request, PlaceOrderHandler handler, IProblemFactory problems, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).Match(
            ok => TypedResults.CreatedAtRoute(ok, "GetOrder", new { orderId = ok.OrderId }),
            error => error switch
            {
                DuplicateSeatsError e => problems.Validation(e, nameof(PlaceOrderRequest.Seats)),
                SeatingNotFoundError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),   // a reference in the body
                _ => problems.From(error),
            });
}
