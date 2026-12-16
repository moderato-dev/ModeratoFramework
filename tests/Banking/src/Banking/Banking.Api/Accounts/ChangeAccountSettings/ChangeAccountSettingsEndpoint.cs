using Banking.Application.Accounts.ChangeAccountSettings;
using Banking.Application.Contracts;
using Banking.Application.Contracts.Accounts;
using Banking.Domain.Shared.Accounts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.JsonPatch.SystemTextJson;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;

namespace Banking.Api.Accounts.ChangeAccountSettings;

// <snippet:change-account-settings-endpoint>
// PATCH (application/json-patch+json), test + replace only: a failed test is 409 (StateConflictError), a refused value 422.
/// <summary>
/// <c>PATCH /api/banking/accounts/{accountId}</c>, <c>application/json-patch+json</c>: changes name and withdrawal limit. Every
/// <c>replace</c> needs a <c>test</c> of the value the client saw; a failing test is 409, a patched value the domain refuses 422.
/// </summary>
public sealed class ChangeAccountSettingsEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPatch("/accounts/{accountId}", HandleAsync)
           .WithName("ChangeAccountSettings")
           .WithSummary("Changes an account's settings with JSON Patch (test before replace).")
           .RequireAuthorization(BankingPermissions.AccountsManage)
           .Audited("audit.accounts.settings-changed")
           .Produces<AccountResponse>()
           .ProducesProblem(StatusCodes.Status400BadRequest)
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> HandleAsync(
        AccountId accountId, JsonPatchDocument<AccountPatch> patch, ChangeAccountSettingsHandler handler, IProblemFactory problems,
        HttpContext context, CancellationToken cancellationToken)
    {
        var current = await handler.GetPatchModelAsync(accountId, cancellationToken);
        if (current.IsFailure)
            return problems.From(current.Error);

        var patched = patch.ApplyWithTests(current.Value.Model);
        if (patched.IsFailure)
            return problems.From(patched.Error);

        return (await handler.HandleAsync(accountId, patched.Value, current.Value.Version, cancellationToken)).Match(
            ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
            error => error switch
            {
                // Override: a patched value the domain refuses is 422 (the patch document itself was valid).
                InvalidAccountNameError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                InvalidWithdrawalLimitError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                _ => problems.From(error),
            });
    }
}
// </snippet:change-account-settings-endpoint>
