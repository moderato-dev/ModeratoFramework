using Banking.Application.Contracts;
using Banking.Application.Contracts.Customers;
using Banking.Application.Customers;
using Banking.Domain.Shared.Customers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;

namespace Banking.Api.Customers;

/// <summary>
/// <c>GET</c>/<c>HEAD /api/banking/customers/{customerId}</c>: the customer, with its version as <c>ETag</c>.
/// </summary>
public sealed class GetCustomerEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/customers/{customerId}",
            ([FromRoute] CustomerId customerId, [FromServices] GetCustomerHandler handler, HttpContext context,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(customerId, cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("GetCustomer")
           .WithSummary("Reads a customer.")
           .RequireAuthorization(BankingPermissions.CustomersRead)
           .Produces<CustomerResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
