using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Reservations.Application.Contracts;
using Reservations.Application.Contracts.DiscountCodes;
using Reservations.Application.DiscountCodes;

namespace Reservations.Api.DiscountCodes;

/// <summary>
/// <c>QUERY /api/reservations/discount-codes</c> (JSON body): a page of discount codes by code prefix, activity and
/// performance.
/// </summary>
public sealed class FindDiscountCodesEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/discount-codes",
            async (
                [FromBody] FindDiscountCodesQuery query,
                [FromServices] FindDiscountCodesHandler handler,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(query, cancellationToken)))
           .WithName("FindDiscountCodes")
           .WithSummary("Finds discount codes by code prefix, activity and performance, by code, then ID.")
           .RequireAnyPermission(ReservationsPermissions.DiscountsManage, ReservationsPermissions.Read)
           .ProducesValidationProblem();
}
