using System.Net;
using Catalog.Application.Contracts.Performances.Queries;
using Catalog.Application.Contracts.Performances.Responses;
using Catalog.Domain.Shared.Performances;
using Catalog.IntegrationTests.Fixtures;
using Moderato.Contracts;
using Moderato.Testing.Integration;

namespace Catalog.IntegrationTests.Performances;

[Trait("Category", "slow")]
public sealed class FindPerformancesOverHttp(
    CatalogApi api
) : IClassFixture<CatalogApi>
{
    private const string Route = "/api/catalog/performances";

    [Fact]
    public async Task Performances_are_found_by_hall_state_and_start_range_ordered_by_start()
    {
        using var manager = api.Manager();
        var now = api.Time.GetUtcNow();
        var hallId = await manager.CreateHallAsync();
        var third = await manager.ScheduleAsync(hallId, now.AddDays(3), title: "Third");
        var first = await manager.ScheduleAsync(hallId, now.AddDays(1), title: "First");
        var second = await manager.ScheduleAsync(hallId, now.AddDays(2), title: "Second");
        await manager.ScheduleAsync(await manager.CreateHallAsync(), now.AddDays(2), title: "Other hall");

        using var all = await manager.QueryAsync(Route, new FindPerformancesQuery { HallId = hallId });
        using var range = await manager.QueryAsync(Route, new FindPerformancesQuery
        {
            HallId = hallId,
            StartsFrom = now.AddDays(2),
            StartsBefore = now.AddDays(3),
            State = PerformanceState.Draft,
        });
        using var onSale = await manager.QueryAsync(
            Route,
            new FindPerformancesQuery { HallId = hallId, State = PerformanceState.OnSale });

        Assert.Equal(
            [first, second, third],
            (await all.ReadAsync<PagedResult<PerformanceListItem>>()).Items.Select(p => p.PerformanceId));
        Assert.Equal(
            [second],
            (await range.ReadAsync<PagedResult<PerformanceListItem>>()).Items.Select(p => p.PerformanceId));
        Assert.Empty((await onSale.ReadAsync<PagedResult<PerformanceListItem>>()).Items);
    }

    [Fact]
    public async Task A_page_size_above_100_is_a_validation_problem()
    {
        using var reader = api.Reader();

        using var response = await reader.QueryAsync(Route, new FindPerformancesQuery { PageSize = 101 });

        await response.AssertValidationProblemAsync("PageSize");
    }

    [Fact]
    public async Task Another_tenants_performances_are_not_found()
    {
        using var globex = api.Manager(CatalogApi.Globex);
        var globexHall = await globex.CreateHallAsync();
        await globex.ScheduleAsync(globexHall, api.Time.GetUtcNow().AddDays(1));
        using var acme = api.Reader(CatalogApi.Acme);

        using var response = await acme.QueryAsync(Route, new FindPerformancesQuery { HallId = globexHall });

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Empty((await response.ReadAsync<PagedResult<PerformanceListItem>>()).Items);
    }
}
