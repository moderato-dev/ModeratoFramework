using Banking.Application.Accounts.RenameAccount;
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

namespace Banking.Api.Accounts.RenameAccount;

// <snippet:rename-account-endpoint>
// PUT with If-Match: stale version 412, missing If-Match 428, conflict on save 409.
/// <summary><c>PUT /api/banking/accounts/{accountId}</c> with <c>If-Match</c>: renames an account the client read at that version.</summary>
public sealed class RenameAccountEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/accounts/{accountId}", HandleAsync)
           .WithName("RenameAccount")
           .WithSummary("Renames an account (If-Match required).")
           .RequireAuthorization(BankingPermissions.AccountsManage)
           .RequireIfMatch()
           .Audited("audit.accounts.renamed", (RenameAccountRequest request) => new() { ["accountName"] = request.Name })
           .Produces<AccountResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);

    private static async Task<IResult> HandleAsync(
        AccountId accountId, RenameAccountRequest request, IfMatchVersion expected, RenameAccountHandler handler,
        IProblemFactory problems, HttpContext context, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(accountId, request, expected.Version, cancellationToken)).Match(
            ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
            error => error switch
            {
                InvalidAccountNameError e => problems.Validation(e, nameof(RenameAccountRequest.Name)),
                _ => problems.From(error),   // StaleVersionError 412, ConcurrencyConflictError and AccountClosedError 409
            });
}
// </snippet:rename-account-endpoint>
