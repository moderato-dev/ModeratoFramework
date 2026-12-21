using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

/// <summary>Why a withdrawal fails.</summary>
public union WithdrawError(
    InvalidAmountError, AccountNotFoundError, AccountClosedError, InsufficientFundsError, WithdrawalLimitExceededError, ConcurrencyConflictError)
{
    /// <summary>Widening: a new rule error fails the build here until it is added above.</summary>
    /// <param name="error">The rule error.</param>
    public static implicit operator WithdrawError(WithdrawRuleError error) => error switch
    {
        AccountClosedError e => e,
        InsufficientFundsError e => e,
        WithdrawalLimitExceededError e => e,
    };
}
