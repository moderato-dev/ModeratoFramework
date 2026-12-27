using Banking.Domain.Shared.Accounts;

namespace Banking.Application.Contracts.Accounts.Responses;

/// <summary>An account in a customer's list.</summary>
public sealed record AccountListItem
{
    /// <summary>The ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required AccountId AccountId { get; init; }

    /// <summary>The name.</summary>
    /// <example>Holiday savings</example>
    public required string Name { get; init; }

    /// <summary>The balance in euro.</summary>
    /// <example>125.40</example>
    public required decimal Balance { get; init; }

    /// <summary>Whether the account is closed.</summary>
    /// <example>false</example>
    public required bool IsClosed { get; init; }
}
