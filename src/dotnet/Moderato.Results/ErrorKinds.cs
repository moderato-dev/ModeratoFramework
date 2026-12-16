namespace Moderato.Results;

// The error kinds (ADR-0018): every specific error derives from exactly one (MOD0107). A kind says what went wrong in
// domain terms, never how a boundary answers; the boundary (REST, GraphQL, import, messaging) maps the kind.

/// <summary>
/// Error kind: the object the operation is about does not exist, or the caller may not know it exists (hidden by
/// authorization, another tenant). <c>public sealed record AccountNotFoundError(AccountId AccountId) : NotFound("accounts.not-found");</c>
/// </summary>
public abstract record NotFound : DomainError
{
    /// <summary>Sets the code of the specific error.</summary>
    /// <param name="code">Stable code <c>area.code</c>; also the translation key.</param>
    protected NotFound(string code)
        : base(code)
    {
    }
}

/// <summary>
/// Error kind: an object the input refers to (not the object the operation is about) does not exist or is hidden.
/// <c>public sealed record UnknownBranchError(BranchCode Branch) : InvalidReference("branches.unknown");</c>
/// </summary>
public abstract record InvalidReference : DomainError
{
    /// <summary>Sets the code of the specific error.</summary>
    /// <param name="code">Stable code <c>area.code</c>; also the translation key.</param>
    protected InvalidReference(string code)
        : base(code)
    {
    }
}

/// <summary>
/// Error kind: the object's current state does not allow the operation (closed, not pending, already sent).
/// <c>public sealed record AccountClosedError(AccountId AccountId) : StateConflict("accounts.closed");</c>
/// </summary>
public abstract record StateConflict : DomainError
{
    /// <summary>Sets the code of the specific error.</summary>
    /// <param name="code">Stable code <c>area.code</c>; also the translation key.</param>
    protected StateConflict(string code)
        : base(code)
    {
    }
}

/// <summary>
/// Error kind: a business rule forbids the operation (a limit, a policy).
/// <c>public sealed record MaxAccountsReachedError(int Actual, int Maximum) : RuleViolation("accounts.max-reached");</c>
/// </summary>
public abstract record RuleViolation : DomainError
{
    /// <summary>Sets the code of the specific error.</summary>
    /// <param name="code">Stable code <c>area.code</c>; also the translation key.</param>
    protected RuleViolation(string code)
        : base(code)
    {
    }
}

/// <summary>
/// Error kind: a value is not valid (empty, too long, out of range). The error names the domain concept, never a request
/// field: the boundary maps it to its own field.
/// <c>public sealed record InvalidAccountNameError(AccountNameProblem Reason) : Invalid("accounts.name-invalid");</c>
/// </summary>
public abstract record Invalid : DomainError
{
    /// <summary>Sets the code of the specific error.</summary>
    /// <param name="code">Stable code <c>area.code</c>; also the translation key.</param>
    protected Invalid(string code)
        : base(code)
    {
    }
}

/// <summary>
/// Error kind: the object changed since it was read (<see cref="ConcurrencyConflictError"/>, <see cref="StaleVersionError"/>);
/// trying again on fresh data may succeed.
/// </summary>
public abstract record Concurrency : DomainError
{
    /// <summary>Sets the code of the specific error.</summary>
    /// <param name="code">Stable code <c>area.code</c>; also the translation key.</param>
    protected Concurrency(string code)
        : base(code)
    {
    }
}
