using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

/// <summary>Why closing an account fails.</summary>
public union CloseAccountError(AccountNotFoundError, AccountNotEmptyError, ConcurrencyConflictError);
