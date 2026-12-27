using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Reservations.Application.Contracts.Seatings.Responses;
using Reservations.Application.Contracts;
using Reservations.Application.Seatings;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Api.Seatings;

public sealed class GetSeatMapEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/performances/{performanceId}/seat-map",
            (
                [FromRoute] PerformanceId performanceId,
                [FromServices] GetSeatMapHandler handler,
                HttpContext context,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(new GetSeatMapQuery(performanceId), cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("GetSeatMap")
           .WithSummary(
               "Reads a performance's seat map: every seat's state and the current price per zone and ticket type; "
               + "ETag = version.")
           .RequireAnyPermission(
               ReservationsPermissions.OrdersPlace,
               ReservationsPermissions.OrdersManage,
               ReservationsPermissions.Read)
           .Produces<SeatMapResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
