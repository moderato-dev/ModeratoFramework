using Moderato.Results;

namespace Banking.Domain.Shared.Accounts;

/// <summary>Why changing an account's settings (<c>PATCH</c>) fails.</summary>
public union ChangeAccountSettingsError(
    InvalidAccountNameError, InvalidWithdrawalLimitError, AccountNotFoundError, AccountClosedError, ConcurrencyConflictError);
