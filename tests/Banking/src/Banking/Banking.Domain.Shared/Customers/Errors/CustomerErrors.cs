using Moderato.Results;

namespace Banking.Domain.Shared.Customers.Errors;

/// <summary>The errors of a customer.</summary>
public static partial class CustomerErrors
{
    /// <summary>No customer with this ID, or one the caller may not know about.</summary>
    /// <param name="CustomerId">The ID asked for.</param>
    public sealed record NotFound(CustomerId CustomerId) : NotFoundError("customers.not-found");

    /// <summary>A blocked customer cannot open accounts.</summary>
    /// <param name="CustomerId">The blocked customer.</param>
    public sealed record Blocked(CustomerId CustomerId) : RuleViolationError("customers.blocked");

    /// <summary>The sanctions screening lists this name: the bank may not register the customer.</summary>
    public sealed record Sanctioned() : RuleViolationError("customers.sanctioned");

    /// <summary>The customer name is not valid.</summary>
    /// <param name="Reason">What is wrong.</param>
    public sealed record InvalidName(CustomerNameProblem Reason) : InvalidError("customers.name-invalid");
}
