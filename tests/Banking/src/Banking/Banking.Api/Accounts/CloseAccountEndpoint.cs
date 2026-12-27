using Banking.Application.Accounts;
using Banking.Application.Contracts.Accounts.Responses;
using Banking.Application.Contracts;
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

public sealed class CloseAccountEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/accounts/{accountId}/close",
            ([FromRoute] AccountId accountId, [FromServices] CloseAccountHandler handler, HttpContext context,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(new CloseAccountCommand(accountId), cancellationToken).ToResult(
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
