using Banking.Application.Contracts;
using Banking.Application.Contracts.Customers;
using Banking.Application.Customers;
using Banking.Domain.Shared.Customers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;

namespace Banking.Api.Customers;

/// <summary>
/// <c>POST /api/banking/customers/{customerId}/block</c>: blocks a customer (no new accounts). Repeating it changes
/// nothing.
/// </summary>
public sealed class BlockCustomerEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/customers/{customerId}/block",
            ([FromRoute] CustomerId customerId, [FromServices] BlockCustomerHandler handler, HttpContext context,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(customerId, cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("BlockCustomer")
           .WithSummary("Blocks a customer: no new accounts.")
           .RequireAuthorization(BankingPermissions.CustomersBlock)
           .Audited("audit.customers.blocked")
           .Produces<CustomerResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
}
