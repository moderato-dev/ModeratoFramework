using Moderato.Results;

namespace Moderato.AspNetCore.ProblemDetails.Tests.Fixtures;

// Errors as Banking.Domain.Shared declares them (example-domain.md); translated through locales/*.json.
public sealed record InvalidAccountNameError(AccountNameProblem Reason) : DomainError("accounts.name-invalid");

public sealed record CustomerNotFoundError(long CustomerId) : DomainError("customers.not-found");

public sealed record MaxAccountsReachedError(int Actual, int Maximum) : DomainError("accounts.max-reached");

public sealed record CustomerBlockedError(long CustomerId) : DomainError("customers.blocked");

public enum AccountNameProblem
{
    Empty,
    TooLong,
    InvalidCharacters,
}

public union OpenAccountRuleError(MaxAccountsReachedError, CustomerBlockedError);

public union OpenAccountError(InvalidAccountNameError, CustomerNotFoundError,
    MaxAccountsReachedError, CustomerBlockedError, ConcurrencyConflictError)
{
    public static implicit operator OpenAccountError(OpenAccountRuleError error) => error switch
    {
        MaxAccountsReachedError e => e,
        CustomerBlockedError e => e,
    };
}
