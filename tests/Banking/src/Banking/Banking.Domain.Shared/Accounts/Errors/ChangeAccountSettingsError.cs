using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

/// <summary>Why changing an account's settings (<c>PATCH</c>) fails.</summary>
public union ChangeAccountSettingsError(
    InvalidAccountNameError, InvalidWithdrawalLimitError, AccountNotFoundError, AccountClosedError, ConcurrencyConflictError);
