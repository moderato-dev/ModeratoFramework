using Moderato.Results;

namespace Banking.Domain.Shared.Customers.Errors;

public static partial class CustomerErrors
{
    public sealed record NotFound(CustomerId CustomerId) : NotFoundError("customers.not-found");
    public sealed record Blocked(CustomerId CustomerId) : RuleViolationError("customers.blocked");
    public sealed record Sanctioned() : RuleViolationError("customers.sanctioned");
    public sealed record InvalidName(CustomerNameProblem Reason) : InvalidError("customers.name-invalid");
}
