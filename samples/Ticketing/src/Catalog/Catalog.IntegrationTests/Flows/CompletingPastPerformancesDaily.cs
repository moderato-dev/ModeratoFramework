using Catalog.Application.Contracts.Performances.Events;
using Catalog.Application.Performances.Jobs;
using Catalog.Domain.Shared.Performances;
using Catalog.IntegrationTests.Fixtures;
using Moderato.Jobs.Abstractions;

namespace Catalog.IntegrationTests.Flows;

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

    [Fact]
    public async Task Completing_is_audited_in_its_scope_for_each_performance()
    {
        using var manager = api.Manager();
        var now = api.Time.GetUtcNow();
        var (_, first) = await manager.ReadyToSellAsync(now, TimeSpan.FromHours(6));
        var (_, second) = await manager.ReadyToSellAsync(now, TimeSpan.FromHours(6));
        await manager.PutOnSaleAsync(first);
        await manager.PutOnSaleAsync(second);

        await api.Jobs.AdvanceAsync(TimeSpan.FromDays(2), api.Time.Advance, Cancellation);

        Assert.Equal("audit.performances.completed", await LastScopeKeyAsync(first));
        Assert.Equal("audit.performances.completed", await LastScopeKeyAsync(second));
    }

    private async Task<string?> LastScopeKeyAsync(PerformanceId performanceId) =>
        (await CatalogTables.ReadOutboxAsync(api.Database.ConnectionString, $"performance:{performanceId.Value}"))
            .Last(row => row.Type == "catalog.audit-recorded.v1")
            .BodyJson.GetProperty("scopeKey").GetString();
}
