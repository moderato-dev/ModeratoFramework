using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Idempotency;
using Moderato.AspNetCore.ProblemDetails;
using Reservations.Application.Contracts;
using Reservations.Application.Contracts.Orders;
using Reservations.Application.Orders;
using Reservations.Domain.Shared.Seatings.Errors;

namespace Reservations.Api.Orders;

/// <summary>
/// <c>POST /api/reservations/orders</c> with <c>Idempotency-Key</c>: holds seats for 15 minutes in a new order at
/// today's prices.
/// </summary>
public sealed class PlaceOrderEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/orders",
            (
                [FromBody] PlaceOrderRequest request,
                [FromServices] PlaceOrderHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(request, cancellationToken).ToCreated(
                    "GetOrder",
                    ok => new { orderId = ok.OrderId },
                    error => error switch
                    {
                        SeatingErrors.DuplicateSeats e => Problems.Validation(e, nameof(PlaceOrderRequest.Seats)),
                        _ => Problems.From(error),
                    }))
           .WithName("PlaceOrder")
           .WithSummary(
               "Holds up to 8 seats of a performance on sale for 15 minutes, all or nothing, in a new order priced "
               + "now.")
           .RequireAuthorization(ReservationsPermissions.OrdersPlace)
           .RequireIdempotencyKey()
           .Audited("audit.orders.placed", (PlaceOrderRequest request) => new() { ["seats"] = request.Seats.Count })
           .Produces<PlaceOrderResponse>(StatusCodes.Status201Created)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
