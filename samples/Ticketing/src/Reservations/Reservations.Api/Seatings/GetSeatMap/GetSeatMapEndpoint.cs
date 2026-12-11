using Reservations.Application.Contracts;
using Reservations.Application.Contracts.Seatings;
using Reservations.Application.Seatings.GetSeatMap;
using Reservations.Domain.Shared.Seatings;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;

namespace Reservations.Api.Seatings.GetSeatMap;

/// <summary>
/// <c>GET|HEAD /reservations/performances/{performanceId}/seat-map</c>: every seat's state and the current prices; ETag = the
/// seating's version (a hold that lapsed shows as free before its release changes the version).
/// </summary>
public sealed class GetSeatMapEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/performances/{performanceId}/seat-map", HandleAsync)
           .WithName("GetSeatMap")
           .WithSummary("Reads a performance's seat map: every seat's state and the current price per zone and ticket type; ETag = version.")
           .RequireAnyPermission(ReservationsPermissions.OrdersPlace, ReservationsPermissions.OrdersManage, ReservationsPermissions.Read)
           .Produces<SeatMapResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);

    private static async Task<IResult> HandleAsync(
        PerformanceId performanceId, GetSeatMapHandler handler, IProblemFactory problems, HttpContext context, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(performanceId, cancellationToken)).Match(
            ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
            error => problems.Create(error, StatusCodes.Status404NotFound));
}
