namespace Banking.Application.Contracts;

// <snippet:banking-message-types>
// <module>.<kebab>.v<n>; a module publishes only names starting with its own.
/// <summary>The message types the module publishes: <c>&lt;module&gt;.&lt;kebab&gt;.v&lt;n&gt;</c>. Consumers subscribe by these names.</summary>
public static class BankingMessageTypes
{
    /// <summary><see cref="Accounts.AccountOpenedIntegrationEvent"/>.</summary>
    public const string AccountOpened = "banking.account-opened.v1";

    /// <summary><see cref="Accounts.DailyBalanceSummaryIntegrationEvent"/>.</summary>
    public const string DailyBalanceSummary = "banking.daily-balance-summary.v1";
}
// </snippet:banking-message-types>
