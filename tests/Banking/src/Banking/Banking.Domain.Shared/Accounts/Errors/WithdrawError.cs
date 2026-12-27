using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

public union WithdrawError(
    AccountErrors.InvalidAmount,
    AccountErrors.NotFound,
    AccountErrors.Closed,
    AccountErrors.InsufficientFunds,
    AccountErrors.WithdrawalLimitExceeded,
    ConcurrencyConflictError);
