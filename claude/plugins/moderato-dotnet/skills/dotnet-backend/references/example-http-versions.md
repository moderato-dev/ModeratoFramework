# Example: GET with ETag, PUT with If-Match, PATCH (use cases on an existing aggregate)

Source: `tests/Banking/src/Banking/Banking.Api/Accounts`. The version of the aggregate is the `ETag`; a write names the version it read. Contracts, handler, POST: [example-application-api.md](example-application-api.md).

<!-- snippet: get-account-endpoint -->
```csharp
// Banking.Api/Accounts/GetAccountEndpoint.cs — GET + HEAD, ETag = version; 304 on If-None-Match, no body for HEAD. The endpoint checks the permission, the handler the account.
public sealed class GetAccountEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/accounts/{accountId}",
            async ([FromRoute] AccountId accountId, [FromServices] GetAccountHandler handler, HttpContext context,
                   CancellationToken cancellationToken) =>
                await handler.HandleAsync(new GetAccountQuery(accountId), cancellationToken)
                    .ToResult(ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("GetAccount")
           .WithSummary("Reads an account.")
           .RequireAuthorization(BankingPolicies.AccountsReadOrReadOwn)
           // A scope only when the module's policy sets the entity to Reads; fail-closed; names the ids shown
           .AuditedRead(
               "audit.accounts.viewed",
               "banking",
               "account",
               (AccountId accountId) => new() { ["accountId"] = accountId.ToString() },
               (AccountResponse account) => [account.AccountId.ToString()])
           .Produces<AccountResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
```

<!-- snippet: rename-account-endpoint -->
```csharp
// Banking.Api/Accounts/RenameAccountEndpoint.cs — PUT with If-Match: stale version 412, missing If-Match 428, conflict on save 409.
public sealed class RenameAccountEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/accounts/{accountId}",
            ([FromRoute] AccountId accountId, [FromBody] RenameAccountRequest request, IfMatchVersion expected,
             [FromServices] RenameAccountHandler handler, HttpContext context, CancellationToken cancellationToken) =>
                handler.HandleAsync(
                    new RenameAccountCommand(accountId, request, expected.Version),
                    cancellationToken).ToResult(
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
```

<!-- snippet: rename-account-handler -->
```csharp
// Banking.Application/Accounts/RenameAccountHandler.cs — Load, compare the version, one domain method, save.
public sealed record RenameAccountCommand(AccountId AccountId, RenameAccountRequest Request, long ExpectedVersion);

public sealed class RenameAccountHandler(
    IAccountRepository accounts
) : ICommandHandler<RenameAccountCommand, Result<AccountResponse, RenameAccountError>>
{
    public async Task<Result<AccountResponse, RenameAccountError>> HandleAsync(
        RenameAccountCommand command,
        CancellationToken cancellationToken)
    {
        var name = AccountName.Create(command.Request.Name);
        if (name.IsFailure)
            return name.Failure;

        var account = await accounts.GetAsync(command.AccountId, cancellationToken);
        if (account is null)
            return new AccountErrors.NotFound(command.AccountId);

        if (account.Version != command.ExpectedVersion)
            return new StaleVersionError(command.ExpectedVersion, account.Version);

        var renamed = account.Rename(name.Value);
        if (renamed.IsFailure)
            return renamed.Failure;

        var saved = await accounts.SaveAsync(account, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return account.ToResponse();
    }
}
```
The handler gets `expected.Version` and returns `StaleVersionError` when the stored version differs (412), `ConcurrencyConflictError` when a save in between wins (409).

<!-- snippet: change-account-settings-endpoint -->
```csharp
// Banking.Api/Accounts/ChangeAccountSettingsEndpoint.cs — PATCH (application/json-patch+json), test + replace only: a failed test is 409 (StateConflictError), a refused value 422.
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
```
