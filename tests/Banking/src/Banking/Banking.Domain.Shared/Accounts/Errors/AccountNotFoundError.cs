using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

/// <summary>No account with this ID, or one the caller may not know about.</summary>
/// <param name="AccountId">The ID asked for.</param>
public sealed record AccountNotFoundError(AccountId AccountId) : NotFoundError("accounts.not-found");
