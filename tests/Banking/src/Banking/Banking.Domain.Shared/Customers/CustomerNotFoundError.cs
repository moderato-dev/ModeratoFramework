using Moderato.Results;

namespace Banking.Domain.Shared.Customers;

/// <summary>No customer with this ID, or one the caller may not know about (404).</summary>
/// <param name="CustomerId">The ID asked for.</param>
public sealed record CustomerNotFoundError(CustomerId CustomerId) : DomainError("customers.not-found");
