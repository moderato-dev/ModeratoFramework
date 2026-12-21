using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Reservations.Application.Contracts;
using Reservations.Application.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes;

namespace Reservations.Api.DiscountCodes;

/// <summary>
/// <c>POST /api/reservations/discount-codes/{discountCodeId}/deactivate</c>: no new order can apply the code
/// (idempotent).
/// </summary>
public sealed class DeactivateDiscountCodeEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/discount-codes/{discountCodeId}/deactivate",
            (
                [FromRoute] DiscountCodeId discountCodeId,
                [FromServices] DeactivateDiscountCodeHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(discountCodeId, cancellationToken).ToNoContent())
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
