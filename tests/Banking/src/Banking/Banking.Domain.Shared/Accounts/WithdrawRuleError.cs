namespace Banking.Domain.Shared.Accounts;

/// <summary>The rules of a withdrawal (the aggregate's errors).</summary>
public union WithdrawRuleError(AccountClosedError, InsufficientFundsError, WithdrawalLimitExceededError);
