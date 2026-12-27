using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Reservations.Application.Contracts;
using Reservations.Application.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes;

namespace Reservations.Api.DiscountCodes;

public sealed class DeactivateDiscountCodeEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/discount-codes/{discountCodeId}/deactivate",
            (
                [FromRoute] DiscountCodeId discountCodeId,
                [FromServices] DeactivateDiscountCodeHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(new DeactivateDiscountCodeCommand(discountCodeId), cancellationToken).ToNoContent())
           .WithName("DeactivateDiscountCode")
           .WithSummary("Deactivates a discount code: orders that hold it keep it, no new order can apply it.")
           .RequireAuthorization(ReservationsPermissions.DiscountsManage)
           .Audited(
               "audit.discount-codes.deactivated",
               (DiscountCodeId discountCodeId) => new() { ["discountCodeId"] = discountCodeId.ToString() })
           .Produces(StatusCodes.Status204NoContent)
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
}
