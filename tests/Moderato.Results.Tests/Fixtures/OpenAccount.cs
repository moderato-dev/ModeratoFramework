namespace Moderato.Results.Tests.Fixtures;

// The Banking "open account" use case in miniature, written as the skills' examples write it.

public sealed record AccountName(string Value)
{
    public static Result<AccountName, InvalidAccountNameError> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return new InvalidAccountNameError("empty");

        if (value.Length > 100)
            return new InvalidAccountNameError("tooLong");

        return new AccountName(value.Trim());
    }
}

public sealed record Account(Guid Id, AccountName Name);

public sealed class CustomerAccounts(
    long customerId,
    bool isBlocked,
    int accountCount
)
{
    public long CustomerId { get; } = customerId;

    public Result<Account, OpenAccountRuleError> OpenAccount(AccountName name)
    {
        if (isBlocked)
            return (OpenAccountRuleError)new CustomerBlockedError(CustomerId);   // case → union: one cast

        if (accountCount >= 5)
            return (OpenAccountRuleError)new MaxAccountsReachedError(accountCount + 1, 5);

        accountCount++;
        return new Account(Guid.CreateVersion7(), name);
    }
}

public sealed class CustomerAccountsRepository(
    CustomerAccounts? customer,
    bool hasConflict
)
{
    public Task<CustomerAccounts?> GetAsync(long customerId, CancellationToken cancellationToken) =>
        Task.FromResult(customer?.CustomerId == customerId ? customer : null);

    public async Task<Result<ConcurrencyConflictError>> SaveAsync(
        CustomerAccounts accounts,
        CancellationToken cancellationToken)
    {
        await Task.Yield();
        if (hasConflict)
            return new ConcurrencyConflictError();

        return Result.Ok();
    }
}

public sealed record OpenAccountResponse(Guid AccountId);

public sealed class OpenAccountHandler(
    CustomerAccountsRepository repository
)
{
    public async Task<Result<OpenAccountResponse, OpenAccountError>> HandleAsync(
        long customerId, string? name, CancellationToken cancellationToken)
    {
        var accountName = AccountName.Create(name);
        if (accountName.IsFailure)
            return (OpenAccountError)accountName.Error;

        var customer = await repository.GetAsync(customerId, cancellationToken);
        if (customer is null)
            return (OpenAccountError)new CustomerNotFoundError(customerId);

        var opened = customer.OpenAccount(accountName.Value);
        if (opened.IsFailure)
            return (OpenAccountError)opened.Error;   // widening operator in OpenAccountError

        var saved = await repository.SaveAsync(customer, cancellationToken);
        if (saved.IsFailure)
            return (OpenAccountError)saved.Error;

        return new OpenAccountResponse(opened.Value.Id);
    }
}

public static class OpenAccountEndpoint
{
    // Exhaustive: removing an arm is CS8509, an error under TreatWarningsAsErrors.
    public static string ToResponse(Result<OpenAccountResponse, OpenAccountError> result) => result.Match(
        success: ok => $"201 {ok.AccountId}",
        failure: error => error switch
        {
            InvalidAccountNameError e => $"400 {e.Code}",
            CustomerNotFoundError e => $"404 {e.Code}",
            MaxAccountsReachedError e => $"422 {e.Code} {e.Actual}/{e.Maximum}",
            CustomerBlockedError e => $"422 {e.Code}",
            ConcurrencyConflictError e => $"409 {e.Code}",
        }
    );
}
