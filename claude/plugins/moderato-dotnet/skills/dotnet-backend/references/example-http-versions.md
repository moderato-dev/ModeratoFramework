# Example: GET with ETag, PUT with If-Match, PATCH

Source: `tests/Banking/src/Banking/Banking.Api/Accounts`. The version of the aggregate is the `ETag`; a write names the version it read. Contracts, handler, POST: [example-application-api.md](example-application-api.md).

<!-- snippet: get-account-endpoint -->
```csharp
// Banking.Api/Accounts/GetAccount/GetAccountEndpoint.cs — GET + HEAD, ETag = version; 304 on If-None-Match, no body for HEAD; not the holder's account is 404 too.
public sealed class GetAccountEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/accounts/{accountId}", HandleAsync)
           .WithName("GetAccount")
           .WithSummary("Reads an account.")
           .RequireAuthorization(BankingPolicies.AccountsReadOrReadOwn)
           .Produces<AccountResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);

    private static async Task<IResult> HandleAsync(
        AccountId accountId, ClaimsPrincipal user, IAuthorizationService authorization, ICurrentUser currentUser,
        GetAccountHandler handler, IProblemFactory problems, HttpContext context, CancellationToken cancellationToken)
    {
        var isStaff = (await authorization.AuthorizeAsync(user, BankingPermissions.AccountsRead)).Succeeded;
        var viewer = isStaff ? AccountViewer.Staff : AccountViewer.Holder(currentUser.UserId ?? string.Empty);
        return (await handler.HandleAsync(accountId, viewer, cancellationToken)).Match(
            ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
            error => problems.Create(error, StatusCodes.Status404NotFound));
    }
}
```

<!-- snippet: rename-account-endpoint -->
```csharp
// Banking.Api/Accounts/RenameAccount/RenameAccountEndpoint.cs — PUT with If-Match: stale version 412, missing If-Match 428, conflict on save 409.
public sealed class RenameAccountEndpoint : IEndpoint
{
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
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> HandleAsync(
        AccountId accountId, RenameAccountRequest request, IfMatchVersion expected, RenameAccountHandler handler,
        IProblemFactory problems, HttpContext context, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(accountId, request, expected.Version, cancellationToken)).Match(
            ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
            error => error switch
            {
                InvalidAccountNameError e => problems.Validation(e, nameof(RenameAccountRequest.Name)),
                AccountNotFoundError e => problems.Create(e, StatusCodes.Status404NotFound),
                AccountClosedError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                StaleVersionError e => problems.Create(e, StatusCodes.Status412PreconditionFailed),
                ConcurrencyConflictError e => problems.Create(e, StatusCodes.Status409Conflict),
            });
}
```
The handler gets `expected.Version` and returns `StaleVersionError` when the stored version differs (412), `ConcurrencyConflictError` when a save in between wins (409).

<!-- snippet: change-account-settings-endpoint -->
```csharp
// Banking.Api/Accounts/ChangeAccountSettings/ChangeAccountSettingsEndpoint.cs — PATCH (application/json-patch+json), test + replace only: a failed test is 409, a rule 422.
public sealed class ChangeAccountSettingsEndpoint : IEndpoint
{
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
        if (current.IsFailure) return problems.Create(current.Error, StatusCodes.Status404NotFound);

        var patched = patch.ApplyWithTests(current.Value.Model);
        if (patched.IsFailure)
            return patched.Error switch
            {
                PatchConflictError e => problems.Create(e, StatusCodes.Status409Conflict),
                InvalidPatchError e => problems.Create(e, StatusCodes.Status400BadRequest),
            };

        return (await handler.HandleAsync(accountId, patched.Value, current.Value.Version, cancellationToken)).Match(
            ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
            error => error switch
            {
                InvalidAccountNameError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                InvalidWithdrawalLimitError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                AccountNotFoundError e => problems.Create(e, StatusCodes.Status404NotFound),
                AccountClosedError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                ConcurrencyConflictError e => problems.Create(e, StatusCodes.Status409Conflict),
            });
    }
}
```
