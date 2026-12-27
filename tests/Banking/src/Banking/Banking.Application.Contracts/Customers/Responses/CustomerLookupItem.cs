using Banking.Domain.Shared.Customers;

namespace Banking.Application.Contracts.Customers.Responses;

/// <summary>A customer in a lookup.</summary>
public sealed record CustomerLookupItem
{
    /// <summary>The ID.</summary>
    /// <example>42</example>
    public required CustomerId CustomerId { get; init; }

    /// <summary>The full name.</summary>
    /// <example>Ada Lovelace</example>
    public required string Name { get; init; }

    /// <summary>How many accounts the customer has open.</summary>
    /// <example>2</example>
    public required int OpenAccounts { get; init; }
}
