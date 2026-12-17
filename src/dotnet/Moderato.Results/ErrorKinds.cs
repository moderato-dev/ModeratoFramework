namespace Moderato.Results;

// The error kinds (ADR-0018): every specific error derives from exactly one (MOD0107). A kind says what went wrong in
// domain terms, never how a boundary answers; the boundary (REST, GraphQL, import, messaging) maps the kind.

/// <summary>
/// Error kind: the object the operation is about does not exist, or the caller may not know it exists (hidden by
/// authorization, another tenant). <c>public sealed record AccountNotFoundError(AccountId AccountId) : NotFoundError("accounts.not-found");</c>
/// </summary>
public abstract record NotFoundError : DomainError
{
    /// <summary>Sets the code of the specific error.</summary>
    /// <param name="code">Stable code <c>area.code</c>; also the translation key.</param>
    protected NotFoundError(string code)
        : base(code)
    {
    }
}

/// <summary>
/// Error kind: an object the input refers to (not the object the operation is about) does not exist or is hidden.
/// <c>public sealed record UnknownBranchError(BranchCode Branch) : InvalidReferenceError("branches.unknown");</c>
/// </summary>
public abstract record InvalidReferenceError : DomainError
{
    /// <summary>Sets the code of the specific error.</summary>
    /// <param name="code">Stable code <c>area.code</c>; also the translation key.</param>
    protected InvalidReferenceError(string code)
        : base(code)
    {
    }
}

/// <summary>
/// Error kind: the object's current state does not allow the operation (closed, not pending, already sent).
/// <c>public sealed record AccountClosedError(AccountId AccountId) : StateConflictError("accounts.closed");</c>
/// </summary>
public abstract record StateConflictError : DomainError
{
    /// <summary>Sets the code of the specific error.</summary>
    /// <param name="code">Stable code <c>area.code</c>; also the translation key.</param>
    protected StateConflictError(string code)
        : base(code)
    {
    }
}

/// <summary>
/// Error kind: a business rule forbids the operation (a limit, a policy).
/// <c>public sealed record MaxAccountsReachedError(int Actual, int Maximum) : RuleViolationError("accounts.max-reached");</c>
/// </summary>
public abstract record RuleViolationError : DomainError
{
    /// <summary>Sets the code of the specific error.</summary>
    /// <param name="code">Stable code <c>area.code</c>; also the translation key.</param>
    protected RuleViolationError(string code)
        : base(code)
    {
    }
}

/// <summary>
/// Error kind: a value is not valid (empty, too long, out of range). The error names the domain concept, never a request
/// field: the boundary maps it to its own field.
/// <c>public sealed record InvalidAccountNameError(AccountNameProblem Reason) : InvalidError("accounts.name-invalid");</c>
/// </summary>
public abstract record InvalidError : DomainError
{
    /// <summary>Sets the code of the specific error.</summary>
    /// <param name="code">Stable code <c>area.code</c>; also the translation key.</param>
    protected InvalidError(string code)
        : base(code)
    {
    }
}

/// <summary>
/// Error kind: the object changed since it was read (<see cref="ConcurrencyConflictError"/>, <see cref="StaleVersionError"/>);
/// trying again on fresh data may succeed.
/// </summary>
public abstract record ConcurrencyError : DomainError
{
    /// <summary>Sets the code of the specific error.</summary>
    /// <param name="code">Stable code <c>area.code</c>; also the translation key.</param>
    protected ConcurrencyError(string code)
        : base(code)
    {
    }
}
