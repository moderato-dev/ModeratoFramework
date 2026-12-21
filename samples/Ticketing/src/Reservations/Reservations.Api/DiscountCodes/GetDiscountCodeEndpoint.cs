using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Reservations.Application.Contracts;
using Reservations.Application.Contracts.DiscountCodes;
using Reservations.Application.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes;

namespace Reservations.Api.DiscountCodes;

/// <summary>
/// <c>GET|HEAD /api/reservations/discount-codes/{discountCodeId}</c>: one discount code for the back office. No ETag:
/// the status changes with the clock, not only with the version, and an ETag can only be the version (a 304 would serve
/// a stale status).
/// </summary>
public sealed class GetDiscountCodeEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/discount-codes/{discountCodeId}",
            (
                [FromRoute] DiscountCodeId discountCodeId,
                [FromServices] GetDiscountCodeHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(discountCodeId, cancellationToken).ToOk())
           .WithName("GetDiscountCode")
           .WithSummary(
               "Reads a discount code: validity, redemptions used and remaining, its status now and the paid orders "
               + "that redeemed it.")
           .RequireAuthorization(ReservationsPermissions.DiscountsManage)
           .Produces<DiscountCodeResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
