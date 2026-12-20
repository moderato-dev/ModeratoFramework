using Banking.Application.Contracts;
using Banking.Application.Contracts.Customers;
using Banking.Application.Customers.EligibleCustomers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;

namespace Banking.Api.Customers.EligibleCustomers;

// <snippet:eligible-customers-endpoint>
// lookup: the same rule as the aggregate, paged, HTTP QUERY with the search in the body.
/// <summary><c>QUERY /api/banking/customers/eligible-for-account</c>: the lookup behind "open an account", search in the body.</summary>
public sealed class EligibleCustomersEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/customers/eligible-for-account",
            async ([FromBody] EligibleCustomersQuery query, [FromServices] EligibleCustomersLookupHandler handler,
                   CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(query, cancellationToken)))
           .WithName("EligibleCustomersForAccount")
           .WithSummary("Customers who can open an account now.")
           .RequireAuthorization(BankingPermissions.AccountsOpen)
           .ProducesValidationProblem();
}
// </snippet:eligible-customers-endpoint>
