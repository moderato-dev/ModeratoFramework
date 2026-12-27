namespace Moderato.Results.Tests.Fixtures;

public sealed record InvalidAccountNameError(string Reason) : InvalidError("accounts.name-invalid");

public sealed record MaxAccountsReachedError(int Actual, int Maximum) : RuleViolationError("accounts.max-reached");

public sealed record CustomerBlockedError(long CustomerId) : RuleViolationError("accounts.customer-blocked");

public sealed record CustomerNotFoundError(long CustomerId) : NotFoundError("customers.not-found");

public sealed record AccountClosedError(long AccountId) : StateConflictError("accounts.closed");

public sealed record UnknownBranchError(string BranchCode) : InvalidReferenceError("branches.unknown");

/// <summary>Not a <see cref="DomainError"/>: shows what <see cref="DomainError.From{TError}"/> refuses.</summary>
public sealed record NotADomainError(string Reason);

public union OpenAccountRuleError(MaxAccountsReachedError, CustomerBlockedError);

public union OpenAccountError(InvalidAccountNameError, CustomerNotFoundError,
    MaxAccountsReachedError, CustomerBlockedError, ConcurrencyConflictError);

/// <summary>A union with a union case: <see cref="DomainError.From{TError}"/> unwraps both levels.</summary>
public union NestedError(OpenAccountRuleError, CustomerNotFoundError);

public union NotADomainUnion(NotADomainError, CustomerNotFoundError);

/// <summary>Lists one error and the kind it derives from.</summary>
public union BaseCaseError(CustomerBlockedError, RuleViolationError);
