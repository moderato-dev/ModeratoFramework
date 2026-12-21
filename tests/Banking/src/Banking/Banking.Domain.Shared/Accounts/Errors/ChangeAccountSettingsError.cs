using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

/// <summary>Why changing an account's settings (<c>PATCH</c>) fails.</summary>
public union ChangeAccountSettingsError(
    AccountErrors.InvalidName,
    AccountErrors.InvalidWithdrawalLimit,
    AccountErrors.NotFound,
    AccountErrors.Closed,
    ConcurrencyConflictError);
