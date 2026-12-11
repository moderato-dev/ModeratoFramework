using Moderato.Results;

namespace Banking.Domain.Shared.Accounts;

/// <summary>No account with this ID, or one the caller may not know about (404).</summary>
/// <param name="AccountId">The ID asked for.</param>
public sealed record AccountNotFoundError(AccountId AccountId) : DomainError("accounts.not-found");
