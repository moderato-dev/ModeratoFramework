namespace Banking.Domain.Shared.Accounts.Errors;

/// <summary>The rules of a withdrawal (the aggregate's errors).</summary>
public union WithdrawRuleError(
    AccountErrors.Closed,
    AccountErrors.InsufficientFunds,
    AccountErrors.WithdrawalLimitExceeded);
