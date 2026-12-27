using System.Net;
using System.Net.Http.Headers;
using Catalog.Application.Contracts.Halls.Requests;
using Catalog.IntegrationTests.Fixtures;
using Moderato.Testing.Integration;

namespace Catalog.IntegrationTests.Halls;

[Trait("Category", "slow")]
public sealed class ChangeHallLayoutOverHttp(
    CatalogApi api
) : IClassFixture<CatalogApi>
{
    private static readonly ChangeHallLayoutRequest Bigger = new() { Zones = CatalogCalls.HallOf(120) };

    private static Action<HttpRequestMessage> IfMatch(long version) =>
        request => request.WithIfMatch(new EntityTagHeaderValue($"\"{version}\""));

    [Fact]
    public async Task A_hall_without_performances_to_come_gets_the_new_layout_and_a_new_ETag()
    {
        using var manager = api.Manager();
        var hallId = await manager.CreateHallAsync();

        using var response = await manager.SendAsync(
            HttpMethod.Put,
            $"/api/catalog/halls/{hallId}/layout",
            Bigger,
            IfMatch(1));

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal("\"2\"", response.AssertETag().Tag);
        Assert.Equal(120, (await manager.GetHallAsync(hallId)).Capacity);
    }

    [Fact]
    public async Task Changing_with_a_stale_version_is_412_and_without_If_Match_428()
    {
        using var manager = api.Manager();
        var hallId = await manager.CreateHallAsync();

        using var stale = await manager.SendAsync(
            HttpMethod.Put,
            $"/api/catalog/halls/{hallId}/layout",
            Bigger,
            IfMatch(7));
        using var missing = await manager.SendAsync(HttpMethod.Put, $"/api/catalog/halls/{hallId}/layout", Bigger);

        var problem = await stale.AssertProblemAsync(HttpStatusCode.PreconditionFailed, "concurrency.stale-version");
        Assert.Equal((7L, 1L), (problem.GetParameter<long>("expected"), problem.GetParameter<long>("actual")));
        await missing.AssertProblemAsync(HttpStatusCode.PreconditionRequired, "precondition.if-match-required");
    }

    [Fact]
    public async Task A_hall_with_a_performance_to_come_keeps_its_layout()
    {
        using var manager = api.Manager();
        var hallId = await manager.CreateHallAsync();
        await manager.ScheduleAsync(hallId, api.Time.GetUtcNow().AddDays(3));
        var hall = await manager.GetHallAsync(hallId);

        using var response = await manager.SendAsync(
            HttpMethod.Put,
            $"/api/catalog/halls/{hallId}/layout",
            Bigger,
            IfMatch(hall.Version));

        var problem = await response.AssertProblemAsync(HttpStatusCode.Conflict, "halls.has-future-performances");
        Assert.Equal(1, problem.GetParameter<int>("count"));
        Assert.Equal(8, (await manager.GetHallAsync(hallId)).Capacity);
    }

    [Fact]
    public async Task A_layout_change_is_audited_in_its_scope_with_the_old_and_the_new_capacity()
    {
        using var manager = api.Manager();
        var hallId = await manager.CreateHallAsync();

        using var response = await manager.SendAsync(
            HttpMethod.Put,
            $"/api/catalog/halls/{hallId}/layout",
            Bigger,
            IfMatch(1));
        await response.AssertStatusAsync(HttpStatusCode.OK);

        var records = (await CatalogTables.ReadOutboxAsync(api.Database.ConnectionString, $"hall:{hallId.Value}"))
            .Where(row => row.Type == "catalog.audit-recorded.v1").Select(row => row.BodyJson).ToList();
        var changed = Assert.Single(records, record => record.GetProperty("action").GetString() == "changed");
        Assert.Equal("audit.halls.layout-changed", changed.GetProperty("scopeKey").GetString());
        Assert.Equal(
            ["hallName", "zones"],
            changed.GetProperty("scopeParameters").EnumerateObject().Select(value => value.Name).Order());
        Assert.Equal(CatalogApi.Acme, changed.GetProperty("tenantId").GetString());
        var capacity = changed.GetProperty("changes").EnumerateArray().Single(
            change => change.GetProperty("field").GetString() == "capacity");
        Assert.Equal(
            ("8", "120"),
            (
                capacity.GetProperty("oldValue").GetProperty("value").GetString(),
                capacity.GetProperty("newValue").GetProperty("value").GetString()));
    }
}
