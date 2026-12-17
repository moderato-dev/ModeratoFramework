using Moderato.Results;

namespace Banking.Domain.Shared.Accounts;

/// <summary>Why closing an account fails.</summary>
public union CloseAccountError(AccountNotFoundError, AccountNotEmptyError, ConcurrencyConflictError);
