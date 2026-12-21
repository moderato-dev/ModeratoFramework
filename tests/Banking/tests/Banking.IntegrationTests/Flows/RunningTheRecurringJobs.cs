using Banking.Application.Contracts.Accounts;
using Banking.IntegrationTests.Fixtures;
using Moderato.Context;
using Moderato.Testing.Integration;

namespace Banking.IntegrationTests.Flows;

/// <summary>Recurring jobs on the fake clock: the daily summary once per tenant, the purge once for the host.</summary>
[Trait("Category", "slow")]
public sealed class RunningTheRecurringJobs(
    BankingApi api
) : IClassFixture<BankingApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_tenant_publishes_its_own_daily_balance_summary()
    {
        using var acme = api.Teller(BankingApi.Acme);
        var accountId = await acme.OpenAccountAsync(await acme.RegisterCustomerAsync("Ada Lovelace"));
        await acme.DepositAsync(accountId, 40m);

        await api.Jobs.AdvanceAsync(TimeSpan.FromDays(1), api.Time.Advance, Cancellation);

        var summaries = await api.Database.ReadOutboxAsync(
            "banking",
            DailyBalanceSummaryIntegrationEvent.MessageType,
            Cancellation);
        var byTenant = summaries.GroupBy(s => s.Headers[ContextHeaders.TenantId]).ToDictionary(
            g => g.Key,
            g => g.Last().Body);
        Assert.Equal([BankingApi.Acme, BankingApi.Globex], byTenant.Keys.Order());
        Assert.Equal(
            (1, 40m),
            (
                byTenant[BankingApi.Acme].GetProperty("openAccounts").GetInt32(),
                byTenant[BankingApi.Acme].GetProperty("totalBalance").GetDecimal()));
        Assert.Equal(0, byTenant[BankingApi.Globex].GetProperty("openAccounts").GetInt32());
    }
}
