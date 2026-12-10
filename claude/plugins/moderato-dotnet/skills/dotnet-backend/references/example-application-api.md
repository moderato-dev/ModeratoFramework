# Example: contracts, handler, endpoints, lookup

Contents: request/response/event · handler · POST endpoint · GET with ETag · QUERY lookup.

```csharp
// Banking.Application.Contracts/Accounts/OpenAccountRequest.cs
public sealed record OpenAccountRequest
{
    /// <example>Holiday savings</example>
    [Required, MaxLength(AccountConstants.NameMaxLength), RegularExpression(AccountConstants.NamePattern)]
    public required string Name { get; init; }
}

public sealed record OpenAccountResponse
{
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required Guid AccountId { get; init; }
}

/// <summary>Account opened. Consumer: Notifications (welcome mail). In AsyncAPI.
/// Infrastructure adds tenant, trace context, audit scope to the envelope.</summary>
public sealed record AccountOpenedIntegrationEvent(CustomerId CustomerId, AccountId AccountId);
```

```csharp
// Banking.Application/Accounts/OpenAccount/OpenAccountHandler.cs — coordinates only
public sealed class OpenAccountHandler(ICustomerAccountsRepository repository, TimeProvider time)
{
    public async Task<Result<OpenAccountResponse, OpenAccountError>> HandleAsync(
        CustomerId customerId, OpenAccountRequest request, CancellationToken cancellationToken)
    {
        var name = AccountName.Create(request.Name);
        if (name.IsFailure) return (OpenAccountError)name.Error;

        var customer = await repository.GetAsync(customerId, cancellationToken);
        if (customer is null) return (OpenAccountError)new CustomerNotFoundError(customerId);

        var opened = customer.OpenAccount(name.Value, time);
        if (opened.IsFailure)
            return opened.Error switch
            {
                MaxAccountsReachedError e => (OpenAccountError)e,
                CustomerBlockedError e => (OpenAccountError)e,
            };

        var saved = await repository.SaveAsync(customer, cancellationToken);
        if (saved.IsFailure) return (OpenAccountError)saved.Error;

        return new OpenAccountResponse { AccountId = opened.Value.Id.Value };
    }
}
```

```csharp
// Banking.Api/Accounts/OpenAccount/OpenAccountEndpoint.cs
public static class OpenAccountEndpoint
{
    public static RouteHandlerBuilder Map(IEndpointRouteBuilder app) =>
        app.MapPost("/customers/{customerId:long}/accounts", HandleAsync)
           .WithName("OpenAccount")
           .WithSummary("Opens a new bank account for a customer.")
           .RequireAuthorization(BankingPermissions.Accounts.Open)
           .Audited("audit.accounts.opened")
           .RequireIdempotencyKey()
           .Produces<OpenAccountResponse>(StatusCodes.Status201Created)
           .ProducesValidationProblem()
           .ProducesProblem(404).ProducesProblem(409).ProducesProblem(422);

    private static async Task<IResult> HandleAsync(long customerId, OpenAccountRequest request,
        OpenAccountHandler handler, IProblemFactory problems, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new CustomerId(customerId), request, cancellationToken);
        return result.Match(
            ok => Results.Created($"/banking/accounts/{ok.AccountId}", ok),
            error => error switch   // exhaustive: unmapped error = build error
            {
                InvalidAccountNameError e => problems.Validation(e, nameof(OpenAccountRequest.Name)),
                CustomerNotFoundError e => problems.Create(e, 404),
                MaxAccountsReachedError e => problems.Create(e, 422),
                CustomerBlockedError e => problems.Create(e, 422),
                ConcurrencyConflictError e => problems.Create(e, 409),
            });
    }
}
```

```csharp
// Banking.Api/Accounts/GetAccount/GetAccountEndpoint.cs — ETag, HEAD, 304
public static class GetAccountEndpoint
{
    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/accounts/{accountId:guid}", HandleAsync)
           .WithName("GetAccount")
           .RequireAuthorization(BankingPermissions.Accounts.Read)
           .Produces<AccountResponse>().Produces(304).ProducesProblem(404);
        app.MapMethods("/accounts/{accountId:guid}", [HttpMethods.Head], HandleAsync)
           .RequireAuthorization(BankingPermissions.Accounts.Read);
    }

    // Other tenant or no read right → 404 too.
    private static async Task<IResult> HandleAsync(Guid accountId, GetAccountHandler handler,
        IProblemFactory problems, HttpContext context, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(new AccountId(accountId), cancellationToken)).Match(
            ok => Results.Ok(ok).WithETag(ok.Version, context),   // 304 on match, no body for HEAD
            error => problems.Create(error, 404));
}
```

```csharp
// Lookup: same rule as the aggregate, paged, HTTP QUERY
public sealed record EligibleCustomersQuery : PageRequest
{
    /// <example>jans</example>
    [MaxLength(100)] public string? Search { get; init; }
}

public sealed class EligibleCustomersLookupHandler(IEligibleCustomersReadStore store)
{
    // Default sort: Name, CustomerId.
    public Task<PagedResult<CustomerLookupItem>> HandleAsync(EligibleCustomersQuery query, CancellationToken cancellationToken) =>
        store.GetEligibleAsync(query, AccountConstants.MaxAccountsPerCustomer, cancellationToken);
}

app.MapMethods("/customers/eligible-for-account", ["QUERY"],
        async (EligibleCustomersQuery query, EligibleCustomersLookupHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.HandleAsync(query, ct)))
   .WithName("EligibleCustomersForAccount")
   .RequireAuthorization(BankingPermissions.Accounts.Open)
   .Produces<PagedResult<CustomerLookupItem>>();
```
