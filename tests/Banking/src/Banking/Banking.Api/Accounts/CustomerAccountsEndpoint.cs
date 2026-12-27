using Banking.Application.Accounts;
using Banking.Application.Contracts.Accounts.Queries;
using Banking.Application.Contracts.Accounts.Responses;
using Banking.Application.Contracts;
using Banking.Domain.Shared.Customers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Contracts;

namespace Banking.Api.Accounts;

public sealed class CustomerAccountsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/customers/{customerId}/accounts",
            (
                [FromRoute] CustomerId customerId,
                [AsParameters] CustomerAccountsQuery query,
                [FromServices] CustomerAccountsHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(new ListCustomerAccountsQuery(customerId, query), cancellationToken).ToOk())
           .WithName("CustomerAccounts")
           .WithSummary("Lists a customer's accounts, oldest first.")
           .RequireAuthorization(BankingPermissions.AccountsRead)
           .Produces<PagedResult<AccountListItem>>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
