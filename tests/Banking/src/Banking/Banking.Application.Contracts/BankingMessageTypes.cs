namespace Banking.Application.Contracts;

/// <summary>The message types the module publishes: <c>&lt;module&gt;.&lt;kebab&gt;.v&lt;n&gt;</c>. Consumers subscribe by these names.</summary>
public static class BankingMessageTypes
{
    /// <summary><see cref="Accounts.AccountOpenedIntegrationEvent"/>.</summary>
    public const string AccountOpened = "banking.account-opened.v1";

    /// <summary><see cref="Accounts.DailyBalanceSummaryIntegrationEvent"/>.</summary>
    public const string DailyBalanceSummary = "banking.daily-balance-summary.v1";
}
