using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

/// <summary>The withdrawal is larger than the balance.</summary>
/// <param name="Balance">The balance.</param>
/// <param name="Requested">The amount asked for.</param>
public sealed record InsufficientFundsError(decimal Balance, decimal Requested) : RuleViolationError("accounts.insufficient-funds");
