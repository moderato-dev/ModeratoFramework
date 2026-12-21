using Moderato.Results;

namespace Moderato.AspNetCore.ProblemDetails.Tests.Fixtures;

// Errors as Banking.Domain.Shared declares them (example-domain.md); translated through locales/*.json.
public sealed record InvalidAccountNameError(AccountNameProblem Reason) : InvalidError("accounts.name-invalid");

public sealed record CustomerNotFoundError(long CustomerId) : NotFoundError("customers.not-found");

public sealed record MaxAccountsReachedError(int Actual, int Maximum) : RuleViolationError("accounts.max-reached");

public sealed record CustomerBlockedError(long CustomerId) : RuleViolationError("customers.blocked");

public sealed record AccountClosedError(long AccountId) : StateConflictError("accounts.closed");

public sealed record UnknownBranchError(string BranchCode) : InvalidReferenceError("branches.unknown");

/// <summary>
/// Derives from <see cref="DomainError"/> without a kind (MOD0107 outside test projects): <c>From</c> refuses it.
/// </summary>
public sealed record KindlessError() : DomainError("tests.kindless");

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

public union RenameError(InvalidAccountNameError, CustomerNotFoundError);
