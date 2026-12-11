using Banking.Application.Contracts;
using Banking.Application.Contracts.Customers;
using Banking.Application.Customers.GetCustomer;
using Banking.Domain.Shared.Customers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;

namespace Banking.Api.Customers.GetCustomer;

/// <summary><c>GET</c>/<c>HEAD /banking/customers/{customerId}</c>: the customer, with its version as <c>ETag</c>.</summary>
public sealed class GetCustomerEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/customers/{customerId}", HandleAsync)
           .WithName("GetCustomer")
           .WithSummary("Reads a customer.")
           .RequireAuthorization(BankingPermissions.CustomersRead)
           .Produces<CustomerResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);

    private static async Task<IResult> HandleAsync(
        CustomerId customerId, GetCustomerHandler handler, IProblemFactory problems, HttpContext context, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(customerId, cancellationToken)).Match(
            ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
            error => problems.Create(error, StatusCodes.Status404NotFound));
}
