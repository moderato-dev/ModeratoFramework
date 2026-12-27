using Banking.Domain.Shared.Accounts;

namespace Banking.Application.Contracts.Accounts.Responses;

/// <summary>An account's balance after money moved.</summary>
public sealed record BalanceResponse
{
    /// <summary>The account.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required AccountId AccountId { get; init; }

    /// <summary>The balance in euro.</summary>
    /// <example>175.65</example>
    public required decimal Balance { get; init; }

    /// <summary>The account's version after the change.</summary>
    /// <example>4</example>
    public required long Version { get; init; }
}
