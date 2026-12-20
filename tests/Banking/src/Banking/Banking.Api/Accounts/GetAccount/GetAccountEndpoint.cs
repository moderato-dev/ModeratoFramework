using Banking.Application.Accounts.GetAccount;
using Banking.Application.Contracts.Accounts;
using Banking.Domain.Shared.Accounts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;

namespace Banking.Api.Accounts.GetAccount;

// <snippet:get-account-endpoint>
// GET + HEAD, ETag = version; 304 on If-None-Match, no body for HEAD. The endpoint checks the permission, the handler the account.
/// <summary>
/// <c>GET</c>/<c>HEAD /api/banking/accounts/{accountId}</c>: the account with its version as <c>ETag</c>. A holder (read-own)
/// gets 404 for an account that is not theirs, as for one that does not exist (the handler decides).
/// </summary>
public sealed class GetAccountEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/accounts/{accountId}",
            async ([FromRoute] AccountId accountId, [FromServices] GetAccountHandler handler, HttpContext context,
                   CancellationToken cancellationToken) =>
                await handler.HandleAsync(accountId, cancellationToken)
                    .ToResult(ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("GetAccount")
           .WithSummary("Reads an account.")
           .RequireAuthorization(BankingPolicies.AccountsReadOrReadOwn)
           .Produces<AccountResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
// </snippet:get-account-endpoint>
