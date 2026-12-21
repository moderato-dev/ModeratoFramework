using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

public union ChangeAccountSettingsError(
    AccountErrors.InvalidName,
    AccountErrors.InvalidWithdrawalLimit,
    AccountErrors.NotFound,
    AccountErrors.Closed,
    ConcurrencyConflictError);
