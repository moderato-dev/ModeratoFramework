using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

/// <summary>The withdrawal is larger than the account's withdrawal limit.</summary>
/// <param name="Limit">The limit.</param>
/// <param name="Requested">The amount asked for.</param>
public sealed record WithdrawalLimitExceededError(decimal Limit, decimal Requested) : RuleViolationError("accounts.withdrawal-limit-exceeded");
