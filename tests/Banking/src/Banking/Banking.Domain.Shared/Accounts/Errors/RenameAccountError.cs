using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

/// <summary>Why renaming an account (<c>PUT</c> with <c>If-Match</c>) fails.</summary>
public union RenameAccountError(
    AccountErrors.InvalidName,
    AccountErrors.NotFound,
    AccountErrors.Closed,
    StaleVersionError,
    ConcurrencyConflictError);
