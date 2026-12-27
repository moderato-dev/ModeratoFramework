using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Payments.Application.Contracts.Payments.Queries;
using Payments.Application.Contracts;
using Payments.Application.Payments;

namespace Payments.Api.Payments;

public sealed class FindPaymentsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("",
            async (
                [FromBody] FindPaymentsQuery query,
                [FromServices] FindPaymentsHandler handler,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(query, cancellationToken)))
           .WithName("FindPayments")
           .WithSummary("Finds payments by state, order, customer and start time, newest first, then ID.")
           .RequireAuthorization(PaymentsPermissions.Read)
           .ProducesValidationProblem();
}
