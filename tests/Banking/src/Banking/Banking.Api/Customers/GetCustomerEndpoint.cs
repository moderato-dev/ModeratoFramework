using Banking.Application.Contracts;
using Banking.Application.Contracts.Customers.Queries;
using Banking.Application.Contracts.Customers.Responses;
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

public sealed class GetCustomerEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/customers/{customerId}",
            ([FromRoute] CustomerId customerId, [FromServices] GetCustomerHandler handler, HttpContext context,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(new GetCustomerQuery(customerId), cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("GetCustomer")
           .WithSummary("Reads a customer.")
           .RequireAuthorization(BankingPermissions.CustomersRead)
           .Produces<CustomerResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
