# Example: contracts, handler, endpoint, lookup

Source: `tests/Banking/src/Banking/Banking.Application.Contracts`, `Banking.Application`, `Banking.Api`. Contents: request/response · handler · POST · QUERY lookup. GET with ETag, PUT with If-Match, PATCH: [example-http-versions.md](example-http-versions.md).

<!-- snippet: open-account-request open-account-response -->
```csharp
// Banking.Application.Contracts/Accounts/OpenAccountRequest.cs
/// <summary>Opens an account for a customer.</summary>
public sealed record OpenAccountRequest
{
    /// <summary>The account's name.</summary>
    /// <example>Holiday savings</example>
    [Required, MaxLength(AccountConstants.NameMaxLength), RegularExpression(AccountConstants.NamePattern)]
    public required string Name { get; init; }
}

// Banking.Application.Contracts/Accounts/OpenAccountResponse.cs
/// <summary>The opened account.</summary>
public sealed record OpenAccountResponse
{
    /// <summary>The new account's ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required AccountId AccountId { get; init; } // typed in code, a plain string on the wire
}
```

<!-- snippet: open-account-handler -->
```csharp
// Banking.Application/Accounts/OpenAccount/OpenAccountHandler.cs — coordinates only: check input, load, call the aggregate, save.
public sealed class OpenAccountHandler(ICustomerRepository customers, IAccountRepository accounts, TimeProvider time)
{
    public async Task<Result<OpenAccountResponse, OpenAccountError>> HandleAsync(
        CustomerId customerId, OpenAccountRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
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

<!-- snippet: open-account-endpoint -->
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

<!-- snippet: eligible-customers-query eligible-customers-endpoint -->
```csharp
// Banking.Application.Contracts/Customers/EligibleCustomersQuery.cs
/// <summary>Customers who can open an account now (not blocked, below the maximum of open accounts); HTTP <c>QUERY</c>.</summary>
public sealed record EligibleCustomersQuery : PageRequest
{
    /// <summary>Part of the name, case-insensitive.</summary>
    /// <example>love</example>
    [MaxLength(CustomerConstants.NameMaxLength)]
    public string? Search { get; init; }
}

// Banking.Api/Customers/EligibleCustomers/EligibleCustomersEndpoint.cs — lookup: the same rule as the aggregate, paged, HTTP QUERY with the search in the body.
public sealed class EligibleCustomersEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/customers/eligible-for-account", HandleAsync)
           .WithName("EligibleCustomersForAccount")
           .WithSummary("Customers who can open an account now.")
           .RequireAuthorization(BankingPermissions.AccountsOpen)
           .ProducesValidationProblem();

    private static async Task<Ok<PagedResult<CustomerLookupItem>>> HandleAsync(
        EligibleCustomersQuery query, EligibleCustomersLookupHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
}
```
GET list: `CustomerAccountsEndpoint` binds `[AsParameters] CustomerAccountsQuery query` (a `PageRequest`) → `TypedResults.Ok(page)`.
