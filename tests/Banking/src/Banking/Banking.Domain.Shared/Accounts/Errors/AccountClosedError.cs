using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

/// <summary>A closed account takes no deposits, withdrawals or changes.</summary>
/// <param name="AccountId">The closed account.</param>
public sealed record AccountClosedError(AccountId AccountId) : StateConflictError("accounts.closed");
