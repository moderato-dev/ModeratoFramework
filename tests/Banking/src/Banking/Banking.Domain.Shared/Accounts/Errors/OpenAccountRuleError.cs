using Banking.Domain.Shared.Customers.Errors;

namespace Banking.Domain.Shared.Accounts.Errors;

// <snippet:open-account-rule-error>
// the aggregate's rules.
/// <summary>The rules of opening an account (the aggregate's errors).</summary>
public union OpenAccountRuleError(CustomerErrors.Blocked, AccountErrors.MaxReached);
// </snippet:open-account-rule-error>
