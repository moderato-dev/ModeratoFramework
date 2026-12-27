using Catalog.Application.Contracts.Performances.Queries;
using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Contracts;

namespace Catalog.IntegrationTests.Flows;

[Trait("Category", "slow")]
public sealed class ReadingTitlesFromAnotherModule(
    CatalogApi api
) : IClassFixture<CatalogApi>
{
    [Fact]
    public async Task Another_module_reads_the_titles_of_its_tenants_performances_only()
    {
        using var acme = api.Manager();
        using var globex = api.Manager(CatalogApi.Globex);
        var nextWeek = api.Time.GetUtcNow().AddDays(7);
        var mine = await acme.ScheduleAsync(await acme.CreateHallAsync(), nextWeek, title: "Hamlet");
        var theirs = await globex.ScheduleAsync(await globex.CreateHallAsync(), nextWeek, title: "Macbeth");
        await using var scope = api.TenantScope(CatalogApi.Acme);

        var titles = await scope.ServiceProvider
            .GetRequiredService<IQueryHandler<GetTitlesQuery, IReadOnlyDictionary<PerformanceId, string>>>()
            .HandleAsync(new GetTitlesQuery([mine, theirs]), TestContext.Current.CancellationToken);

        Assert.Equal(new Dictionary<PerformanceId, string> { [mine] = "Hamlet" }, titles);
    }
}
