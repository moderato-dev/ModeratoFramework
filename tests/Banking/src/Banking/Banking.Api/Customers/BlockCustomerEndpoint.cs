using Banking.Application.Contracts.Customers.Responses;
using Banking.Application.Contracts;
using Banking.Application.Customers;
using Banking.Domain.Shared.Customers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;

namespace Banking.Api.Customers;

public sealed class BlockCustomerEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/customers/{customerId}/block",
            ([FromRoute] CustomerId customerId, [FromServices] BlockCustomerHandler handler, HttpContext context,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(new BlockCustomerCommand(customerId), cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("BlockCustomer")
           .WithSummary("Blocks a customer: no new accounts.")
           .RequireAuthorization(BankingPermissions.CustomersBlock)
           .Audited("audit.customers.blocked")
           .Produces<CustomerResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
}
