# Example: contracts, handler, endpoints, lookup

Source: `tests/Banking/src/Banking/Banking.Application.Contracts`, `Banking.Application`, `Banking.Api`. Contents: request/response · handler · POST · GET with ETag · PUT with If-Match · PATCH · QUERY lookup.

```csharp
// Banking.Application.Contracts/Accounts/OpenAccountRequest.cs — data annotations + example on every property
public sealed record OpenAccountRequest
{
    /// <summary>The account's name.</summary>
    /// <example>Holiday savings</example>
    [Required, MaxLength(AccountConstants.NameMaxLength), RegularExpression(AccountConstants.NamePattern)]
    public required string Name { get; init; }
}

public sealed record OpenAccountResponse
{
    /// <summary>The new account's ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required AccountId AccountId { get; init; }   // typed in code, a plain string on the wire
}
```

```csharp
// Banking.Application/Accounts/OpenAccount/OpenAccountHandler.cs — coordinates only
public sealed class OpenAccountHandler(ICustomerRepository customers, IAccountRepository accounts, TimeProvider time)
{
    public async Task<Result<OpenAccountResponse, OpenAccountError>> HandleAsync(
        CustomerId customerId, OpenAccountRequest request, CancellationToken cancellationToken)
    {
        var name = AccountName.Create(request.Name);
        if (name.IsFailure) return (OpenAccountError)name.Error;

        var customer = await customers.GetAsync(customerId, cancellationToken);
        if (customer is null) return (OpenAccountError)new CustomerNotFoundError(customerId);

        var openAccounts = await accounts.CountOpenAsync(customerId, cancellationToken);
        var opened = Account.Open(customer, openAccounts, name.Value, time);
        if (opened.IsFailure) return (OpenAccountError)opened.Error;   // widening operator on the union

        var saved = await accounts.SaveAsync(opened.Value, cancellationToken);
        return saved.IsFailure
            ? throw new InvalidOperationException("A new account cannot conflict: its ID is new.")
            : new OpenAccountResponse { AccountId = opened.Value.Id };
    }
}
```

```csharp
// Banking.Api/Accounts/OpenAccount/OpenAccountEndpoint.cs
public sealed class OpenAccountEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/customers/{customerId}/accounts", HandleAsync)
           .WithName("OpenAccount")
           .WithSummary("Opens a new bank account for a customer.")
           .RequireAuthorization(BankingPermissions.AccountsOpen)
           .RequireIdempotencyKey()
           .Audited("audit.accounts.opened", (OpenAccountRequest request) => new() { ["accountName"] = request.Name })
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> HandleAsync(
        CustomerId customerId, OpenAccountRequest request, OpenAccountHandler handler, IProblemFactory problems, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(customerId, request, cancellationToken)).Match(
            ok => TypedResults.Created($"/banking/accounts/{ok.AccountId}", ok),
            error => error switch   // exhaustive: an unmapped error is a build error
            {
                InvalidAccountNameError e => problems.Validation(e, nameof(OpenAccountRequest.Name)),
                CustomerNotFoundError e => problems.Create(e, StatusCodes.Status404NotFound),
                CustomerBlockedError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                MaxAccountsReachedError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
            });
}
```

```csharp
// GetAccountEndpoint.Map — GET + HEAD, ETag = version
app.MapGetAndHead("/accounts/{accountId}", HandleAsync)
   .WithName("GetAccount").RequireAuthorization(BankingPolicies.AccountsReadOrReadOwn)
   .Produces<AccountResponse>().ProducesETag().ProducesProblem(StatusCodes.Status404NotFound);
// … ok => TypedResults.Ok(ok).WithETag(ok.Version, context)       // 304 on If-None-Match, no body for HEAD
// … error => problems.Create(error, StatusCodes.Status404NotFound)  // not the holder's account → 404 too

// RenameAccountEndpoint.Map — PUT with If-Match; handler returns StaleVersionError (412) or ConcurrencyConflictError (409)
app.MapPut("/accounts/{accountId}", HandleAsync).RequireIfMatch()
   .Audited("audit.accounts.renamed", (RenameAccountRequest request) => new() { ["accountName"] = request.Name });
// HandleAsync(AccountId accountId, RenameAccountRequest request, IfMatchVersion expected, RenameAccountHandler handler, …)
//   handler.HandleAsync(accountId, request, expected.Version, ct)
```

```csharp
// ChangeAccountSettingsEndpoint — PATCH (application/json-patch+json), test + replace only
var current = await handler.GetPatchModelAsync(accountId, cancellationToken);              // AccountPatch + version
if (current.IsFailure) return problems.Create(current.Error, StatusCodes.Status404NotFound);
var patched = patch.ApplyWithTests(current.Value.Model);                                   // JsonPatchDocument<AccountPatch>
if (patched.IsFailure)
    return patched.Error switch
    {
        PatchConflictError e => problems.Create(e, StatusCodes.Status409Conflict),         // a test failed: fields listed
        InvalidPatchError e => problems.Create(e, StatusCodes.Status400BadRequest),
    };
// handler.HandleAsync(accountId, patched.Value, current.Value.Version, ct): rules → 422, version guard → 409
```

```csharp
// Banking.Application.Contracts/Customers/EligibleCustomersQuery.cs — lookup: same rule as the aggregate, paged, HTTP QUERY
public sealed record EligibleCustomersQuery : PageRequest
{
    /// <summary>Part of the name, case-insensitive.</summary>
    /// <example>love</example>
    [MaxLength(CustomerConstants.NameMaxLength)]
    public string? Search { get; init; }
}

// Banking.Api/Customers/EligibleCustomers/EligibleCustomersEndpoint.cs
app.MapQuery("/customers/eligible-for-account", HandleAsync)
   .WithName("EligibleCustomersForAccount").RequireAuthorization(BankingPermissions.AccountsOpen).ProducesValidationProblem();
private static async Task<Ok<PagedResult<CustomerLookupItem>>> HandleAsync(
    EligibleCustomersQuery query, EligibleCustomersLookupHandler handler, CancellationToken cancellationToken) =>
    TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));

// GET list: CustomerAccountsEndpoint binds `[AsParameters] CustomerAccountsQuery query` (a PageRequest) → TypedResults.Ok(page)
```
