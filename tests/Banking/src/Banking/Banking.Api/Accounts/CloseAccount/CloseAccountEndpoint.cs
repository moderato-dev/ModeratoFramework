using Banking.Application.Accounts.CloseAccount;
using Banking.Application.Contracts;
using Banking.Application.Contracts.Accounts;
using Banking.Domain.Shared.Accounts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Results;

namespace Banking.Api.Accounts.CloseAccount;

/// <summary><c>POST /banking/accounts/{accountId}/close</c>: closes an empty account. Repeating it changes nothing.</summary>
public sealed class CloseAccountEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/accounts/{accountId}/close", HandleAsync)
           .WithName("CloseAccount")
           .WithSummary("Closes an empty account.")
           .RequireAuthorization(BankingPermissions.AccountsManage)
           .Audited("audit.accounts.closed")
           .Produces<AccountResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> HandleAsync(
        AccountId accountId, CloseAccountHandler handler, IProblemFactory problems, HttpContext context, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(accountId, cancellationToken)).Match(
            ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
            error => error switch
            {
                AccountNotFoundError e => problems.Create(e, StatusCodes.Status404NotFound),
                AccountNotEmptyError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                ConcurrencyConflictError e => problems.Create(e, StatusCodes.Status409Conflict),
            });
}
