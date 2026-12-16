using Moderato.Results;

namespace Banking.Domain.Shared.Customers;

// <snippet:customer-blocked-error>
/// <summary>A blocked customer cannot open accounts (422).</summary>
/// <param name="CustomerId">The blocked customer.</param>
public sealed record CustomerBlockedError(CustomerId CustomerId) : DomainError("customers.blocked");
// </snippet:customer-blocked-error>
