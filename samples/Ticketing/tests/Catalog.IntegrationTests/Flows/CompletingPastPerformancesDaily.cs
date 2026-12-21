using Catalog.Application.Contracts.Performances;
using Catalog.Application.Performances.Jobs;
using Catalog.Domain.Shared.Performances;
using Catalog.IntegrationTests.Fixtures;
using Moderato.Jobs.Abstractions;

namespace Catalog.IntegrationTests.Flows;

/// <summary>
/// The daily job, per tenant, on fake time: what ended on sale is completed and subscribers hear of it.
/// </summary>
[Trait("Category", "slow")]
public sealed class CompletingPastPerformancesDaily(
    CatalogApi api
) : IClassFixture<CatalogApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public void The_job_is_scheduled_daily_in_the_organisers_time_zone_for_every_tenant()
    {
        var recurring = Assert.Single(api.Jobs.Recurring, job => job.JobName == CompletePastPerformancesJob.Name);

        Assert.Equal(
            ("0 4 * * *", "Europe/Brussels", RecurringScope.PerTenant),
            (recurring.Cron, recurring.TimeZoneId, recurring.Scope));
    }

    [Fact]
    public async Task Performances_on_sale_that_ended_are_completed_in_every_tenant_and_subscribers_hear_of_it()
    {
        using var acme = api.Manager(CatalogApi.Acme);
        using var globex = api.Manager(CatalogApi.Globex);
        var now = api.Time.GetUtcNow();
        var (_, acmeShow) = await acme.ReadyToSellAsync(now, TimeSpan.FromHours(6));
        var (_, globexShow) = await globex.ReadyToSellAsync(now, TimeSpan.FromHours(6));
        var (_, later) = await acme.ReadyToSellAsync(now, TimeSpan.FromDays(10));
        var draft = await acme.ScheduleAsync(await acme.CreateHallAsync(), now.AddHours(6));
        foreach (var (client, id) in new[] { (acme, acmeShow), (globex, globexShow), (acme, later) })
            await client.PutOnSaleAsync(id);

        await api.Jobs.AdvanceAsync(TimeSpan.FromDays(2), api.Time.Advance, Cancellation);
        await api.RelayAsync(Cancellation);

        Assert.Equal(PerformanceState.Completed, (await acme.GetPerformanceAsync(acmeShow)).State);
        Assert.Equal(PerformanceState.Completed, (await globex.GetPerformanceAsync(globexShow)).State);
        Assert.Equal(PerformanceState.OnSale, (await acme.GetPerformanceAsync(later)).State);
        Assert.Equal(PerformanceState.Draft, (await acme.GetPerformanceAsync(draft)).State);
        Assert.Equal(
            new HashSet<PerformanceId> { acmeShow, globexShow },
            api.Probe.Of<PerformanceCompletedIntegrationEvent>().Select(e => e.PerformanceId).ToHashSet());
        Assert.Empty(api.Jobs.Dead);
    }
}
