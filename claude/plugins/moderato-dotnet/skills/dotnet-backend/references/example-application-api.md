# Example: contracts, handler, endpoint, lookup

Source: `tests/Banking/src/Banking/Banking.Application.Contracts`, `Banking.Application`, `Banking.Api`. Contents: request/response · handler · POST · QUERY lookup. GET with ETag, PUT with If-Match, PATCH: [example-http-versions.md](example-http-versions.md).

<!-- snippet: open-account-request open-account-response -->
```csharp
// Banking.Application.Contracts/Accounts/Requests/OpenAccountRequest.cs
/// <summary>Opens an account for a customer.</summary>
public sealed record OpenAccountRequest
{
    /// <summary>The account's name.</summary>
    /// <example>Holiday savings</example>
    [Required, MaxLength(StringLengths.Name), RegularExpression(AccountConstants.NamePattern)]
    public required string Name { get; init; }
}

// Banking.Application.Contracts/Accounts/Responses/OpenAccountResponse.cs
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
// Banking.Application/Accounts/OpenAccountHandler.cs — coordinates only: check input, load, call the aggregate, save.
public sealed record OpenAccountCommand(CustomerId CustomerId, OpenAccountRequest Request);

public sealed class OpenAccountHandler(
    ICustomerRepository customers,
    IAccountRepository accounts,
    IOptionsSnapshot<AccountLimitSettings> limits,
    TimeProvider time,
    IAuditScopeFactory audits
) : ICommandHandler<OpenAccountCommand, Result<OpenAccountResponse, OpenAccountError>>
{
    public async Task<Result<OpenAccountResponse, OpenAccountError>> HandleAsync(
        OpenAccountCommand command,
        CancellationToken cancellationToken)
    {
        var name = AccountName.Create(command.Request.Name);
        if (name.IsFailure)
            return name.Failure;

        var customer = await customers.GetAsync(command.CustomerId, cancellationToken);
        if (customer is null)
            return new CustomerErrors.NotFound(command.CustomerId);

        var openAccounts = await accounts.CountOpenAsync(command.CustomerId, cancellationToken);
        var opened = Account.Open(
            customer, openAccounts, limits.Value.MaxAccountsPerCustomer, name.Value, time);
        if (opened.IsFailure)
            return opened.Failure;

        using var audit = audits.Begin("audit.accounts.opened", ("accountName", opened.Value.Name.Value));

        var saved = await accounts.SaveAsync(opened.Value, cancellationToken);
        return saved.IsFailure
            ? throw new InvalidOperationException("A new account cannot conflict: its ID is new.")
            : new OpenAccountResponse { AccountId = opened.Value.Id };
    }
}
```

<!-- snippet: open-account-endpoint -->
```csharp
// Banking.Api/Accounts/OpenAccountEndpoint.cs
public sealed class OpenAccountEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/customers/{customerId}/accounts",
            (
                [FromRoute] CustomerId customerId,
                [FromBody] OpenAccountRequest request,
                [FromServices] OpenAccountHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(new OpenAccountCommand(customerId, request), cancellationToken).ToCreated(
                    "GetAccount",
                    ok => new { accountId = ok.AccountId },
                    error => error switch
                    {
                        // the boundary names the field
                        AccountErrors.InvalidName e => Problems.Validation(e, nameof(OpenAccountRequest.Name)),
                        // every other error by its kind: NotFoundError 404, RuleViolationError 422
                        _ => Problems.From(error),
                    }))
           .WithName("OpenAccount")
           .WithSummary("Opens a new bank account for a customer.")
           .RequireAuthorization(BankingPermissions.AccountsOpen)
           .RequireIdempotencyKey()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
```

<!-- snippet: eligible-customers-query eligible-customers-endpoint -->
```csharp
// Banking.Application.Contracts/Customers/Queries/EligibleCustomersQuery.cs
/// <summary>
/// Customers who can open an account now (not blocked, below the maximum of open accounts); HTTP <c>QUERY</c>.
/// </summary>
public sealed record EligibleCustomersQuery : PageRequest, IQuery<PagedResult<CustomerLookupItem>>
{
    /// <summary>Part of the name, case-insensitive.</summary>
    /// <example>love</example>
    [MaxLength(StringLengths.Name)]
    public string? Search { get; init; }
}

// Banking.Api/Customers/EligibleCustomersEndpoint.cs — lookup: the same rule as the aggregate, paged, HTTP QUERY with the search in the body.
public sealed class EligibleCustomersEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/customers/eligible-for-account",
            async ([FromBody] EligibleCustomersQuery query, [FromServices] EligibleCustomersLookupHandler handler,
                   CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(query, cancellationToken)))
           .WithName("EligibleCustomersForAccount")
           .WithSummary("Customers who can open an account now.")
           .RequireAuthorization(BankingPermissions.AccountsOpen)
           .ProducesValidationProblem();
}
```
<!-- snippet: customer-accounts-query -->
```csharp
// Banking.Application.Contracts/Accounts/Queries/CustomerAccountsQuery.cs
/// <summary>A page of a customer's accounts, oldest first by default; bound from the query string.</summary>
public sealed record CustomerAccountsQuery : PageRequest
{
    /// <summary>Whether closed accounts are listed too.</summary>
    /// <example>false</example>
    public bool IsClosedIncluded { get; init; }

    /// <summary>The column to sort on.</summary>
    /// <example>Balance</example>
    public AccountSort Sort { get; init; }

    /// <summary>The order of that column.</summary>
    /// <example>Descending</example>
    public SortDirection Direction { get; init; }
}
```
GET list: `CustomerAccountsEndpoint` binds `[AsParameters] CustomerAccountsQuery query` (a `PageRequest`) → `.ToOk()`. `AccountSort`: enum `OpenedAt` (first = default), `Balance`, with the string converter.
