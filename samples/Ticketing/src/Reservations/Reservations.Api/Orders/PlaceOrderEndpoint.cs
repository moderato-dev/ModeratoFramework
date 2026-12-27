using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Idempotency.AspNetCore;
using Reservations.Application.Contracts.Orders.Requests;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Application.Contracts;
using Reservations.Application.Orders;
using Reservations.Domain.Shared.Seatings.Errors;

namespace Reservations.Api.Orders;

public sealed class PlaceOrderEndpoint : IEndpoint
{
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
