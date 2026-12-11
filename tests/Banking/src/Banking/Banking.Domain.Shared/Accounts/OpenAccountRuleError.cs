using Banking.Domain.Shared.Customers;

namespace Banking.Domain.Shared.Accounts;

/// <summary>The rules of opening an account (the aggregate's errors).</summary>
public union OpenAccountRuleError(CustomerBlockedError, MaxAccountsReachedError);
