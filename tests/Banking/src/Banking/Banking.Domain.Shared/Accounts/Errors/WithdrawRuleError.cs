namespace Banking.Domain.Shared.Accounts.Errors;

public union WithdrawRuleError(
    AccountErrors.Closed,
    AccountErrors.InsufficientFunds,
    AccountErrors.WithdrawalLimitExceeded);
