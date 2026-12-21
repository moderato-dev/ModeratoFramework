using Moderato.Results;

namespace Moderato.AspNetCore.ProblemDetails.Tests.Fixtures;

/// <summary>Test double of the use case: the customer id and the name pick the outcome.</summary>
public sealed class OpenAccountHandler
{
    public const long UnknownCustomer = 404;
    public const long ConflictingCustomer = 409;
    public const long FullCustomer = 422;
    public const long BlockedCustomer = 423;
    public const string ReservedName = "Reserved";

    public static readonly Guid OpenedAccountId = Guid.Parse("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47");

    private readonly int _maximumAccounts = 5;

    public Task<Result<OpenAccountResponse, OpenAccountError>> HandleAsync(
        long customerId, OpenAccountRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Handle(customerId, request.Name));
    }

    private Result<OpenAccountResponse, OpenAccountError> Handle(long customerId, string name)
    {
        if (name == ReservedName)
            return (OpenAccountError)new InvalidAccountNameError(AccountNameProblem.InvalidCharacters);

        if (customerId == UnknownCustomer)
            return (OpenAccountError)new CustomerNotFoundError(customerId);

        var opened = OpenAccount(customerId);
        if (opened.IsFailure)
            return (OpenAccountError)opened.Error;

        if (customerId == ConflictingCustomer)
            return (OpenAccountError)new ConcurrencyConflictError();

        return new OpenAccountResponse { AccountId = opened.Value };
    }

    private Result<Guid, OpenAccountRuleError> OpenAccount(long customerId) => customerId switch
    {
        FullCustomer => (OpenAccountRuleError)new MaxAccountsReachedError(
            Actual: _maximumAccounts,
            Maximum: _maximumAccounts),
        BlockedCustomer => (OpenAccountRuleError)new CustomerBlockedError(customerId),
        _ => OpenedAccountId,
    };
}
