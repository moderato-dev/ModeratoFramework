using Moderato.Results;

namespace Banking.Domain.Shared.Accounts;

/// <summary>An account with money on it cannot be closed (422).</summary>
/// <param name="Balance">The balance left.</param>
public sealed record AccountNotEmptyError(decimal Balance) : DomainError("accounts.not-empty");
