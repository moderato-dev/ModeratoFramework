using Banking.Application.Contracts;
using Banking.Application.Contracts.Customers;
using Banking.Application.Customers.BlockCustomer;
using Banking.Domain.Shared.Customers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;

namespace Banking.Api.Customers.BlockCustomer;

/// <summary><c>POST /api/banking/customers/{customerId}/block</c>: blocks a customer (no new accounts). Repeating it changes nothing.</summary>
public sealed class BlockCustomerEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/customers/{customerId}/block", HandleAsync)
           .WithName("BlockCustomer")
           .WithSummary("Blocks a customer: no new accounts.")
           .RequireAuthorization(BankingPermissions.CustomersBlock)
           .Audited("audit.customers.blocked")
           .Produces<CustomerResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);

    private static async Task<IResult> HandleAsync(
        CustomerId customerId, BlockCustomerHandler handler, IProblemFactory problems, HttpContext context, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(customerId, cancellationToken)).Match(
            ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
            error => problems.From(error));
}
