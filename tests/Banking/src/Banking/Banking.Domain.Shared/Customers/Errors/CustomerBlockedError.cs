using Moderato.Results;

namespace Banking.Domain.Shared.Customers.Errors;

// <snippet:customer-blocked-error>
/// <summary>A blocked customer cannot open accounts.</summary>
/// <param name="CustomerId">The blocked customer.</param>
public sealed record CustomerBlockedError(CustomerId CustomerId) : RuleViolationError("customers.blocked");
// </snippet:customer-blocked-error>
