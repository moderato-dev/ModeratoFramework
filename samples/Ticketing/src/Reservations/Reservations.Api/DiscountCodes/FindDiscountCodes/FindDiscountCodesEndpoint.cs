using Reservations.Application.Contracts;
using Reservations.Application.Contracts.DiscountCodes;
using Reservations.Application.DiscountCodes.FindDiscountCodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Contracts;

namespace Reservations.Api.DiscountCodes.FindDiscountCodes;

/// <summary><c>QUERY /api/reservations/discount-codes</c> (JSON body): a page of discount codes by code prefix, activity and performance.</summary>
public sealed class FindDiscountCodesEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/discount-codes", HandleAsync)
           .WithName("FindDiscountCodes")
           .WithSummary("Finds discount codes by code prefix, activity and performance, by code, then ID.")
           .RequireAnyPermission(ReservationsPermissions.DiscountsManage, ReservationsPermissions.Read)
           .ProducesValidationProblem();

    private static async Task<Ok<PagedResult<DiscountCodeListItem>>> HandleAsync(
        FindDiscountCodesQuery query, FindDiscountCodesHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
}
