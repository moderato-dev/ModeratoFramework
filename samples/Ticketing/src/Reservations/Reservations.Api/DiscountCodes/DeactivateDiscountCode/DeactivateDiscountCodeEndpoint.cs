using Reservations.Application.Contracts;
using Reservations.Application.DiscountCodes.DeactivateDiscountCode;
using Reservations.Domain.Shared.DiscountCodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Results;

namespace Reservations.Api.DiscountCodes.DeactivateDiscountCode;

/// <summary><c>POST /reservations/discount-codes/{discountCodeId}/deactivate</c>: no new order can apply the code (idempotent).</summary>
public sealed class DeactivateDiscountCodeEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/discount-codes/{discountCodeId}/deactivate", HandleAsync)
           .WithName("DeactivateDiscountCode")
           .WithSummary("Deactivates a discount code: orders that hold it keep it, no new order can apply it.")
           .RequireAuthorization(ReservationsPermissions.DiscountsManage)
           .Audited("audit.discount-codes.deactivated", (DiscountCodeId discountCodeId) => new() { ["discountCodeId"] = discountCodeId.ToString() })
           .Produces(StatusCodes.Status204NoContent)
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);

    private static async Task<IResult> HandleAsync(
        DiscountCodeId discountCodeId, DeactivateDiscountCodeHandler handler, IProblemFactory problems, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(discountCodeId, cancellationToken)).Match(
            () => TypedResults.NoContent(),
            error => error switch
            {
                DiscountCodeNotFoundError e => problems.Create(e, StatusCodes.Status404NotFound),
                ConcurrencyConflictError e => problems.Create(e, StatusCodes.Status409Conflict),
            });
}
