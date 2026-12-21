using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

/// <summary>An account with money on it cannot be closed.</summary>
/// <param name="Balance">The balance left.</param>
public sealed record AccountNotEmptyError(decimal Balance) : RuleViolationError("accounts.not-empty");
