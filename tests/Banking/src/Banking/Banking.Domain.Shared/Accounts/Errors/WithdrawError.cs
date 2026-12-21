using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

public union WithdrawError(
    AccountErrors.InvalidAmount,
    AccountErrors.NotFound,
    AccountErrors.Closed,
    AccountErrors.InsufficientFunds,
    AccountErrors.WithdrawalLimitExceeded,
    ConcurrencyConflictError)
{
    public static implicit operator WithdrawError(WithdrawRuleError error) => error switch
    {
        AccountErrors.Closed e => e,
        AccountErrors.InsufficientFunds e => e,
        AccountErrors.WithdrawalLimitExceeded e => e,
    };
}
