using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Customers;

namespace Banking.Application.Contracts.Accounts.Responses;

/// <summary>An account.</summary>
public sealed record AccountResponse
{
    /// <summary>The ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required AccountId AccountId { get; init; }

    /// <summary>The holder.</summary>
    /// <example>42</example>
    public required CustomerId CustomerId { get; init; }

    /// <summary>The name.</summary>
    /// <example>Holiday savings</example>
    public required string Name { get; init; }

    /// <summary>The balance in euro.</summary>
    /// <example>125.40</example>
    public required decimal Balance { get; init; }

    /// <summary>The most the holder can withdraw at once, in euro.</summary>
    /// <example>1000</example>
    public required decimal WithdrawalLimit { get; init; }

    /// <summary>Whether the account is closed.</summary>
    /// <example>false</example>
    public required bool IsClosed { get; init; }

    /// <summary>When the account was opened.</summary>
    /// <example>2026-03-02T09:00:00+00:00</example>
    public required DateTimeOffset OpenedAt { get; init; }

    /// <summary>The version: the <c>ETag</c>, and the <c>If-Match</c> of a change.</summary>
    /// <example>3</example>
    public required long Version { get; init; }
}
