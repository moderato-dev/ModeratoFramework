using Banking.Application.Accounts.CustomerAccounts;
using Banking.Application.Contracts;
using Banking.Application.Contracts.Accounts;
using Banking.Domain.Shared.Customers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Contracts;

namespace Banking.Api.Accounts.CustomerAccounts;

/// <summary><c>GET /banking/customers/{customerId}/accounts?page=1&amp;pageSize=25</c>: a page of the customer's accounts.</summary>
public sealed class CustomerAccountsEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/customers/{customerId}/accounts", HandleAsync)
           .WithName("CustomerAccounts")
           .WithSummary("Lists a customer's accounts, oldest first.")
           .RequireAuthorization(BankingPermissions.AccountsRead)
           .Produces<PagedResult<AccountListItem>>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound);

    private static async Task<IResult> HandleAsync(
        CustomerId customerId, [AsParameters] CustomerAccountsQuery query, CustomerAccountsHandler handler, IProblemFactory problems,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(customerId, query, cancellationToken)).Match(
            ok => TypedResults.Ok(ok),
            error => problems.Create(error, StatusCodes.Status404NotFound));
}
