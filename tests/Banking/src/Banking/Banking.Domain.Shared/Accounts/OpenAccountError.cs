using Banking.Domain.Shared.Customers;

namespace Banking.Domain.Shared.Accounts;

/// <summary>Why opening an account fails (the use case's errors). A new account cannot conflict: no concurrency error.</summary>
public union OpenAccountError(InvalidAccountNameError, CustomerNotFoundError, CustomerBlockedError, MaxAccountsReachedError)
{
    /// <summary>Widening: a new rule error fails the build here until it is added above.</summary>
    /// <param name="error">The rule error.</param>
    public static implicit operator OpenAccountError(OpenAccountRuleError error) => error switch
    {
        CustomerBlockedError e => e,
        MaxAccountsReachedError e => e,
    };
}
