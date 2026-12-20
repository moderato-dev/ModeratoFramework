# Example: GET with ETag, PUT with If-Match, PATCH

Source: `tests/Banking/src/Banking/Banking.Api/Accounts`. The version of the aggregate is the `ETag`; a write names the version it read. Contracts, handler, POST: [example-application-api.md](example-application-api.md).

<!-- snippet: get-account-endpoint -->
```csharp
// Banking.Api/Accounts/GetAccount/GetAccountEndpoint.cs — GET + HEAD, ETag = version; 304 on If-None-Match, no body for HEAD; not the holder's account is 404 too.
public sealed class GetAccountEndpoint : IEndpoint
{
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
```

<!-- snippet: rename-account-endpoint -->
```csharp
// Banking.Api/Accounts/RenameAccount/RenameAccountEndpoint.cs — PUT with If-Match: stale version 412, missing If-Match 428, conflict on save 409.
public sealed class RenameAccountEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/accounts/{accountId}",
            ([FromRoute] AccountId accountId, [FromBody] RenameAccountRequest request, IfMatchVersion expected,
             [FromServices] RenameAccountHandler handler, HttpContext context, CancellationToken cancellationToken) =>
                handler.HandleAsync(accountId, request, expected.Version, cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
                    error => error switch
                    {
                        InvalidAccountNameError e => Problems.Validation(e, nameof(RenameAccountRequest.Name)),
                        _ => Problems.From(error),   // StaleVersionError 412, ConcurrencyConflictError and AccountClosedError 409
                    }))
           .WithName("RenameAccount")
           .WithSummary("Renames an account (If-Match required).")
           .RequireAuthorization(BankingPermissions.AccountsManage)
           .RequireIfMatch()
           .Audited("audit.accounts.renamed", (RenameAccountRequest request) => new() { ["accountName"] = request.Name })
           .Produces<AccountResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
}
```
The handler gets `expected.Version` and returns `StaleVersionError` when the stored version differs (412), `ConcurrencyConflictError` when a save in between wins (409).

<!-- snippet: change-account-settings-endpoint -->
```csharp
// Banking.Api/Accounts/ChangeAccountSettings/ChangeAccountSettingsEndpoint.cs — PATCH (application/json-patch+json), test + replace only: a failed test is 409 (StateConflictError), a refused value 422.
public sealed class ChangeAccountSettingsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPatch("/accounts/{accountId}",
            async ([FromRoute] AccountId accountId, [FromBody] JsonPatchDocument<AccountPatch> patch,
                   [FromServices] ChangeAccountSettingsHandler handler, HttpContext context, CancellationToken cancellationToken) =>
            {
                var current = await handler.GetPatchModelAsync(accountId, cancellationToken);
                if (current.IsFailure)
                    return Problems.From(current.Error);

                var patched = patch.ApplyWithTests(current.Value.Model);
                if (patched.IsFailure)
                    return Problems.From(patched.Error);

                return await handler.HandleAsync(accountId, patched.Value, current.Value.Version, cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
                    error => error switch
                    {
                        // Override: a patched value the domain refuses is 422 (the patch document itself was valid).
                        InvalidAccountNameError e => Problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                        InvalidWithdrawalLimitError e => Problems.Create(e, StatusCodes.Status422UnprocessableEntity),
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
```
