using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Customers;

namespace Banking.Application.Contracts.Customers.Responses;

/// <summary>A customer.</summary>
public sealed record CustomerResponse
{
    /// <summary>The ID.</summary>
    /// <example>42</example>
    public required CustomerId CustomerId { get; init; }

    /// <summary>The full name.</summary>
    /// <example>Ada Lovelace</example>
    public required string Name { get; init; }

    /// <summary>Whether the bank blocked the customer: no new accounts.</summary>
    /// <example>false</example>
    public required bool IsBlocked { get; init; }

    /// <summary>The first account the customer opened, once recorded.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public AccountId? PrimaryAccountId { get; init; }

    /// <summary>The version: the <c>ETag</c>.</summary>
    /// <example>3</example>
    public required long Version { get; init; }
}
