using Moderato.Results;

namespace Banking.Domain.Shared.Customers.Errors;

/// <summary>No customer with this ID, or one the caller may not know about.</summary>
/// <param name="CustomerId">The ID asked for.</param>
public sealed record CustomerNotFoundError(CustomerId CustomerId) : NotFoundError("customers.not-found");
