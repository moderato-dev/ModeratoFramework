using Moderato.Contracts;

namespace Banking.Application.Contracts.Accounts.Events;

/// <summary>
/// The tenant's totals, published every morning by the recurring job. For reporting.
/// </summary>
/// <param name="Date">The day the summary is for (Europe/Brussels).</param>
/// <param name="OpenAccounts">Open accounts.</param>
/// <param name="TotalBalance">Sum of their balances, in euro.</param>
public sealed record DailyBalanceSummaryIntegrationEvent(DateOnly Date, int OpenAccounts, decimal TotalBalance)
    : IIntegrationEvent<DailyBalanceSummaryIntegrationEvent>
{
    /// <summary>The wire name.</summary>
    public static string MessageType => "banking.daily-balance-summary.v1";
}
