using System.Net;
using Catalog.IntegrationTests.Fixtures;
using Moderato.Testing.Integration;

namespace Catalog.IntegrationTests.Performances;

[Trait("Category", "slow")]
public sealed class GetPerformanceOverHttp(
    CatalogApi api
) : IClassFixture<CatalogApi>
{
    [Fact]
    public async Task A_performance_is_read_with_its_version_as_ETag_304_on_If_None_Match_and_HEAD_without_a_body()
    {
        using var manager = api.Manager();
        var performanceId = await manager.ScheduleAsync(
            await manager.CreateHallAsync(),
            api.Time.GetUtcNow().AddDays(3));
        using var reader = api.Reader();

        using var get = await reader.SendAsync(HttpMethod.Get, $"/api/catalog/performances/{performanceId}");
        using var notModified = await reader.SendAsync(HttpMethod.Get, $"/api/catalog/performances/{performanceId}",
            configure: request => request.WithIfNoneMatch(get.AssertETag()));
        using var head = await reader.SendAsync(HttpMethod.Head, $"/api/catalog/performances/{performanceId}");

        Assert.Equal((HttpStatusCode.OK, "\"1\""), (get.StatusCode, get.AssertETag().Tag));
        Assert.Equal(HttpStatusCode.NotModified, notModified.StatusCode);
        Assert.Empty(await head.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Another_tenants_performance_does_not_exist()
    {
        using var acme = api.Manager(CatalogApi.Acme);
        var performanceId = await acme.ScheduleAsync(await acme.CreateHallAsync(), api.Time.GetUtcNow().AddDays(3));
        using var globex = api.Reader(CatalogApi.Globex);

        using var response = await globex.SendAsync(HttpMethod.Get, $"/api/catalog/performances/{performanceId}");

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "performances.not-found");
    }
}
