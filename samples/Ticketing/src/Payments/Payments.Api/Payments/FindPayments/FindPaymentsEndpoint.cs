using Payments.Application.Contracts;
using Payments.Application.Contracts.Payments;
using Payments.Application.Payments.FindPayments;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Contracts;

namespace Payments.Api.Payments.FindPayments;

/// <summary><c>QUERY /api/payments</c> (JSON body): a page of payments by state, order, customer and start time (back office).</summary>
public sealed class FindPaymentsEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("", HandleAsync)
           .WithName("FindPayments")
           .WithSummary("Finds payments by state, order, customer and start time, newest first, then ID.")
           .RequireAuthorization(PaymentsPermissions.Read)
           .ProducesValidationProblem();

    private static async Task<Ok<PagedResult<PaymentListItem>>> HandleAsync(
        FindPaymentsQuery query, FindPaymentsHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
}
