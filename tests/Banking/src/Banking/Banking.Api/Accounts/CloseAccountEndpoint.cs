using Banking.Application.Accounts;
using Banking.Application.Contracts;
using Banking.Application.Contracts.Accounts;
using Banking.Domain.Shared.Accounts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;

namespace Banking.Api.Accounts;

/// <summary>
/// <c>POST /api/banking/accounts/{accountId}/close</c>: closes an empty account. Repeating it changes nothing.
/// </summary>
public sealed class CloseAccountEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/accounts/{accountId}/close",
            ([FromRoute] AccountId accountId, [FromServices] CloseAccountHandler handler, HttpContext context,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(accountId, cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("CloseAccount")
           .WithSummary("Closes an empty account.")
           .RequireAuthorization(BankingPermissions.AccountsManage)
           .Audited("audit.accounts.closed")
           .Produces<AccountResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
