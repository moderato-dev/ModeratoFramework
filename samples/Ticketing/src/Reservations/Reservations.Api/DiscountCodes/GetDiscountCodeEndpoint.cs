using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Reservations.Application.Contracts.DiscountCodes.Responses;
using Reservations.Application.Contracts;
using Reservations.Application.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes;

namespace Reservations.Api.DiscountCodes;

public sealed class GetDiscountCodeEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/discount-codes/{discountCodeId}",
            (
                [FromRoute] DiscountCodeId discountCodeId,
                [FromServices] GetDiscountCodeHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(new GetDiscountCodeQuery(discountCodeId), cancellationToken).ToOk())
           .WithName("GetDiscountCode")
           .WithSummary(
               "Reads a discount code: validity, redemptions used and remaining, its status now and the paid orders "
               + "that redeemed it.")
           .RequireAuthorization(ReservationsPermissions.DiscountsManage)
           .Produces<DiscountCodeResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
