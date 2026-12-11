using Moderato.Results;

namespace Banking.Domain.Shared.Customers;

/// <summary>A blocked customer cannot open accounts (422).</summary>
/// <param name="CustomerId">The blocked customer.</param>
public sealed record CustomerBlockedError(CustomerId CustomerId) : DomainError("customers.blocked");
