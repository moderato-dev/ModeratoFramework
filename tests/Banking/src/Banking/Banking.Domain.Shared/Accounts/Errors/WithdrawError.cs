using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

/// <summary>Why a withdrawal fails.</summary>
public union WithdrawError(
    AccountErrors.InvalidAmount,
    AccountErrors.NotFound,
    AccountErrors.Closed,
    AccountErrors.InsufficientFunds,
    AccountErrors.WithdrawalLimitExceeded,
    ConcurrencyConflictError)
{
    /// <summary>Widening: a new rule error fails the build here until it is added above.</summary>
    /// <param name="error">The rule error.</param>
    public static implicit operator WithdrawError(WithdrawRuleError error) => error switch
    {
        AccountErrors.Closed e => e,
        AccountErrors.InsufficientFunds e => e,
        AccountErrors.WithdrawalLimitExceeded e => e,
    };
}
