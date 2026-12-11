using Moderato.Results;

namespace Banking.Domain.Shared.Accounts;

/// <summary>The withdrawal is larger than the balance (422).</summary>
/// <param name="Balance">The balance.</param>
/// <param name="Requested">The amount asked for.</param>
public sealed record InsufficientFundsError(decimal Balance, decimal Requested) : DomainError("accounts.insufficient-funds");
