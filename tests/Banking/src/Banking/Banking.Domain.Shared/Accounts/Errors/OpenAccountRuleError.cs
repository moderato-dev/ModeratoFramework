using Banking.Domain.Shared.Customers.Errors;

namespace Banking.Domain.Shared.Accounts.Errors;

// <snippet:open-account-rule-error>
// the aggregate's rules.
public union OpenAccountRuleError(CustomerErrors.Blocked, AccountErrors.MaxReached);
// </snippet:open-account-rule-error>
