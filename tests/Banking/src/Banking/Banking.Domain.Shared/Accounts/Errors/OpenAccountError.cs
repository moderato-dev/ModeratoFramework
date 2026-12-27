using Banking.Domain.Shared.Customers.Errors;

namespace Banking.Domain.Shared.Accounts.Errors;

// <snippet:open-account-error>
// the use case: rule errors + edge errors; a new account cannot conflict.
public union OpenAccountError(
    AccountErrors.InvalidName,
    CustomerErrors.NotFound,
    CustomerErrors.Blocked,
    AccountErrors.MaxReached);
// </snippet:open-account-error>
