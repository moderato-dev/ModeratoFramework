using Banking.Application.Accounts;
using Banking.Application.Contracts;
using Banking.Application.Contracts.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;

namespace Banking.Api.Accounts;

// <snippet:rename-account-endpoint>
// PUT with If-Match: stale version 412, missing If-Match 428, conflict on save 409.
/// <summary>
/// <c>PUT /api/banking/accounts/{accountId}</c> with <c>If-Match</c>: renames an account the client read at that
/// version.
/// </summary>
public sealed class RenameAccountEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/accounts/{accountId}",
            ([FromRoute] AccountId accountId, [FromBody] RenameAccountRequest request, IfMatchVersion expected,
             [FromServices] RenameAccountHandler handler, HttpContext context, CancellationToken cancellationToken) =>
                handler.HandleAsync(accountId, request, expected.Version, cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
                    error => error switch
                    {
                        AccountErrors.InvalidName e => Problems.Validation(e, nameof(RenameAccountRequest.Name)),
                        // StaleVersionError 412, ConcurrencyConflictError and AccountErrors.Closed 409
                        _ => Problems.From(error),
                    }))
           .WithName("RenameAccount")
           .WithSummary("Renames an account (If-Match required).")
           .RequireAuthorization(BankingPermissions.AccountsManage)
           .RequireIfMatch()
           .Audited(
               "audit.accounts.renamed",
               (RenameAccountRequest request) => new() { ["accountName"] = request.Name })
           .Produces<AccountResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
}
// </snippet:rename-account-endpoint>
