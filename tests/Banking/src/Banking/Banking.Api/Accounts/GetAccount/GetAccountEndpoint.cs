using System.Security.Claims;
using Banking.Application.Accounts;
using Banking.Application.Accounts.GetAccount;
using Banking.Application.Contracts;
using Banking.Application.Contracts.Accounts;
using Banking.Domain.Shared.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Context;

namespace Banking.Api.Accounts.GetAccount;

// <snippet:get-account-endpoint>
// GET + HEAD, ETag = version; 304 on If-None-Match, no body for HEAD; not the holder's account is 404 too.
/// <summary>
/// <c>GET</c>/<c>HEAD /api/banking/accounts/{accountId}</c>: the account with its version as <c>ETag</c>. Object-level
/// authorization: a holder (read-own) gets 404 for an account that is not theirs, as for one that does not exist.
/// </summary>
public sealed class GetAccountEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/accounts/{accountId}",
            async ([FromRoute] AccountId accountId, ClaimsPrincipal user, [FromServices] IAuthorizationService authorization,
                   [FromServices] ICurrentUser currentUser, [FromServices] GetAccountHandler handler, HttpContext context,
                   CancellationToken cancellationToken) =>
            {
                var isStaff = (await authorization.AuthorizeAsync(user, BankingPermissions.AccountsRead)).Succeeded;
                var viewer = isStaff ? AccountViewer.Staff : AccountViewer.Holder(currentUser.UserId ?? string.Empty);
                return await handler.HandleAsync(accountId, viewer, cancellationToken)
                    .ToResult(ok => TypedResults.Ok(ok).WithETag(ok.Version, context));
            })
           .WithName("GetAccount")
           .WithSummary("Reads an account.")
           .RequireAuthorization(BankingPolicies.AccountsReadOrReadOwn)
           .Produces<AccountResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
// </snippet:get-account-endpoint>
