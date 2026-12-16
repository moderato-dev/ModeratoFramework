using Banking.Application.Contracts;
using Banking.Application.Contracts.Customers;
using Banking.Application.Customers.EligibleCustomers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Contracts;

namespace Banking.Api.Customers.EligibleCustomers;

// <snippet:eligible-customers-endpoint>
// lookup: the same rule as the aggregate, paged, HTTP QUERY with the search in the body.
/// <summary><c>QUERY /api/banking/customers/eligible-for-account</c>: the lookup behind "open an account", search in the body.</summary>
public sealed class EligibleCustomersEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/customers/eligible-for-account", HandleAsync)
           .WithName("EligibleCustomersForAccount")
           .WithSummary("Customers who can open an account now.")
           .RequireAuthorization(BankingPermissions.AccountsOpen)
           .ProducesValidationProblem();

    private static async Task<Ok<PagedResult<CustomerLookupItem>>> HandleAsync(
        EligibleCustomersQuery query, EligibleCustomersLookupHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
}
// </snippet:eligible-customers-endpoint>
