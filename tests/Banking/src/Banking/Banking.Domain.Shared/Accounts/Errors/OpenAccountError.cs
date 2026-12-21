using Banking.Domain.Shared.Customers.Errors;

namespace Banking.Domain.Shared.Accounts.Errors;

// <snippet:open-account-error>
// the use case: rule errors + edge errors; a new account cannot conflict.
/// <summary>Why opening an account fails (the use case's errors). A new account cannot conflict: no concurrency error.</summary>
public union OpenAccountError(InvalidAccountNameError, CustomerNotFoundError, CustomerBlockedError, MaxAccountsReachedError)
{
    // Widening: a new rule error fails the build here until it is added above.
    public static implicit operator OpenAccountError(OpenAccountRuleError error) => error switch
    {
        CustomerBlockedError e => e,
        MaxAccountsReachedError e => e,
    };
}
// </snippet:open-account-error>
