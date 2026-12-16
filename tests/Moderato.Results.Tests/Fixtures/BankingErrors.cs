namespace Moderato.Results.Tests.Fixtures;

public sealed record InvalidAccountNameError(string Reason) : Invalid("accounts.name-invalid");

public sealed record MaxAccountsReachedError(int Actual, int Maximum) : RuleViolation("accounts.max-reached");

public sealed record CustomerBlockedError(long CustomerId) : RuleViolation("accounts.customer-blocked");

public sealed record CustomerNotFoundError(long CustomerId) : NotFound("customers.not-found");

public sealed record AccountClosedError(long AccountId) : StateConflict("accounts.closed");

public sealed record UnknownBranchError(string BranchCode) : InvalidReference("branches.unknown");

/// <summary>Not a <see cref="DomainError"/>: shows what <see cref="DomainError.From{TError}"/> refuses.</summary>
public sealed record NotADomainError(string Reason);

public union OpenAccountRuleError(MaxAccountsReachedError, CustomerBlockedError);

public union OpenAccountError(InvalidAccountNameError, CustomerNotFoundError,
    MaxAccountsReachedError, CustomerBlockedError, ConcurrencyConflictError)
{
    /// <summary>Widening: exhaustive, so a new rule error fails the build here until it is added above.</summary>
    public static implicit operator OpenAccountError(OpenAccountRuleError error) => error switch
    {
        MaxAccountsReachedError e => e,
        CustomerBlockedError e => e,
    };
}

/// <summary>A union with a union case: <see cref="DomainError.From{TError}"/> unwraps both levels.</summary>
public union NestedError(OpenAccountRuleError, CustomerNotFoundError);

public union NotADomainUnion(NotADomainError, CustomerNotFoundError);
