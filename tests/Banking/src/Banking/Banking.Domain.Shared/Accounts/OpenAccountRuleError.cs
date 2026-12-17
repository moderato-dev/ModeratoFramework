using Banking.Domain.Shared.Customers;

namespace Banking.Domain.Shared.Accounts;

// <snippet:open-account-rule-error>
// the aggregate's rules.
/// <summary>The rules of opening an account (the aggregate's errors).</summary>
public union OpenAccountRuleError(CustomerBlockedError, MaxAccountsReachedError);
// </snippet:open-account-rule-error>
