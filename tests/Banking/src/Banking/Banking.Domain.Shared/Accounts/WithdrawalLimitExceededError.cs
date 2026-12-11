using Moderato.Results;

namespace Banking.Domain.Shared.Accounts;

/// <summary>The withdrawal is larger than the account's withdrawal limit (422).</summary>
/// <param name="Limit">The limit.</param>
/// <param name="Requested">The amount asked for.</param>
public sealed record WithdrawalLimitExceededError(decimal Limit, decimal Requested) : DomainError("accounts.withdrawal-limit-exceeded");
