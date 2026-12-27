using Banking.Application.Accounts;
using Banking.Application.Contracts.Accounts.Requests;
using Banking.Application.Contracts.Accounts.Responses;
using Banking.Application.Contracts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.JsonPatch.SystemTextJson;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;

namespace Banking.Api.Accounts;

// <snippet:change-account-settings-endpoint>
// PATCH (application/json-patch+json), test + replace only: a failed test is 409 (StateConflictError), a refused value
// 422.
public sealed class ChangeAccountSettingsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPatch("/accounts/{accountId}",
            async (
                [FromRoute] AccountId accountId,
                [FromBody] JsonPatchDocument<AccountPatch> patch,
                [FromServices] GetAccountPatchHandler reader,
                [FromServices] ChangeAccountSettingsHandler handler,
                HttpContext context,
                CancellationToken cancellationToken) =>
            {
                var current = await reader.HandleAsync(new GetAccountPatchQuery(accountId), cancellationToken);
                if (current.IsFailure)
                    return Problems.From(current.Error);

                var patched = patch.ApplyWithTests(current.Value.Model);
                if (patched.IsFailure)
                    return Problems.From(patched.Error);

                return await handler.HandleAsync(
                    new ChangeAccountSettingsCommand(accountId, patched.Value, current.Value.Version),
                    cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
                    error => error switch
                    {
                        // Override: a patched value the domain refuses is 422 (the patch document itself was valid).
                        AccountErrors.InvalidName e => Problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                        AccountErrors.InvalidWithdrawalLimit e =>
                            Problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                        _ => Problems.From(error),
                    });
            })
           .WithName("ChangeAccountSettings")
           .WithSummary("Changes an account's settings with JSON Patch (test before replace).")
           .RequireAuthorization(BankingPermissions.AccountsManage)
           .Audited("audit.accounts.settings-changed")
           .Produces<AccountResponse>()
           .ProducesProblem(StatusCodes.Status400BadRequest)
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
// </snippet:change-account-settings-endpoint>
