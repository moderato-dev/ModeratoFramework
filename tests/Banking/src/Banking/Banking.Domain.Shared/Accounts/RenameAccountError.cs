using Moderato.Results;

namespace Banking.Domain.Shared.Accounts;

/// <summary>Why renaming an account (<c>PUT</c> with <c>If-Match</c>) fails.</summary>
public union RenameAccountError(InvalidAccountNameError, AccountNotFoundError, AccountClosedError, StaleVersionError, ConcurrencyConflictError);
