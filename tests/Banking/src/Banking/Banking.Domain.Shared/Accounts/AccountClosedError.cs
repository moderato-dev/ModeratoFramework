using Moderato.Results;

namespace Banking.Domain.Shared.Accounts;

/// <summary>A closed account takes no deposits, withdrawals or changes (422).</summary>
/// <param name="AccountId">The closed account.</param>
public sealed record AccountClosedError(AccountId AccountId) : DomainError("accounts.closed");
