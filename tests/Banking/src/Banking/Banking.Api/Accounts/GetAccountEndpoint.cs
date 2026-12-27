using Banking.Application.Accounts;
using Banking.Application.Contracts.Accounts.Responses;
using Banking.Domain.Shared.Accounts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;

namespace Banking.Api.Accounts;

// <snippet:get-account-endpoint>
// GET + HEAD, ETag = version; 304 on If-None-Match, no body for HEAD. The endpoint checks the permission, the handler
// the account.
public sealed class GetAccountEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/accounts/{accountId}",
            async ([FromRoute] AccountId accountId, [FromServices] GetAccountHandler handler, HttpContext context,
                   CancellationToken cancellationToken) =>
                await handler.HandleAsync(new GetAccountQuery(accountId), cancellationToken)
                    .ToResult(ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("GetAccount")
           .WithSummary("Reads an account.")
           .RequireAuthorization(BankingPolicies.AccountsReadOrReadOwn)
           // <snippet:audited-read>
           // A scope only when the module's policy sets the entity to Reads; fail-closed; names the ids shown
           .AuditedRead(
               "audit.accounts.viewed",
               "banking",
               "account",
               (AccountId accountId) => new() { ["accountId"] = accountId.ToString() },
               (AccountResponse account) => [account.AccountId.ToString()])
           // </snippet:audited-read>
           .Produces<AccountResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
// </snippet:get-account-endpoint>
