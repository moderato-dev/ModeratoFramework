using System.Net;
using System.Text;
using System.Text.Json;
using Catalog.Application.Contracts.Performances.Responses;
using Catalog.IntegrationTests.Fixtures;
using Moderato.Testing.Integration;

namespace Catalog.IntegrationTests.Performances;

[Trait("Category", "slow")]
public sealed class ChangePerformanceOverHttp(
    CatalogApi api
) : IClassFixture<CatalogApi>
{
    private static Task<HttpResponseMessage> PatchAsync(
        HttpClient client,
        object performanceId,
        string operations) =>
        client.SendAsync(
            HttpMethod.Patch,
            $"/api/catalog/performances/{performanceId}",
            new StringContent(operations, Encoding.UTF8, "application/json-patch+json"));

    [Fact]
    public async Task A_patch_that_tests_the_current_title_before_replacing_it_changes_the_title()
    {
        using var manager = api.Manager();
        var performanceId = await manager.ScheduleAsync(
            await manager.CreateHallAsync(),
            api.Time.GetUtcNow().AddDays(4));

        using var response = await PatchAsync(
            manager,
            performanceId,
            """
            [{"op":"test","path":"/title","value":"Swan Lake"},{"op":"replace","path":"/title","value":"Giselle"}]
            """);

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal(
            ("Giselle", "\"2\""),
            ((await response.ReadAsync<PerformanceResponse>()).Title, response.AssertETag().Tag));
    }

    [Fact]
    public async Task A_failing_test_in_the_patch_is_a_409_naming_the_field_and_changes_nothing()
    {
        using var manager = api.Manager();
        var performanceId = await manager.ScheduleAsync(
            await manager.CreateHallAsync(),
            api.Time.GetUtcNow().AddDays(4));

        using var response = await PatchAsync(
            manager,
            performanceId,
            """
            [{"op":"test","path":"/title","value":"Nutcracker"},{"op":"replace","path":"/title","value":"Giselle"}]
            """);

        var problem = await response.AssertProblemAsync(HttpStatusCode.Conflict, "patch.conflict");
        Assert.Equal(["/title"], problem.GetParameter<string[]>("fields") ?? []);
        Assert.Equal("Swan Lake", (await manager.GetPerformanceAsync(performanceId)).Title);
    }

    [Fact]
    public async Task A_replace_without_a_test_is_a_bad_request()
    {
        using var manager = api.Manager();
        var performanceId = await manager.ScheduleAsync(
            await manager.CreateHallAsync(),
            api.Time.GetUtcNow().AddDays(4));

        using var response = await PatchAsync(
            manager,
            performanceId,
            """[{"op":"replace","path":"/title","value":"Giselle"}]""");

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "patch.invalid");
    }

    [Fact]
    public async Task A_draft_moves_but_a_performance_on_sale_keeps_its_times()
    {
        using var manager = api.Manager();
        var draft = await manager.GetPerformanceAsync(
            await manager.ScheduleAsync(await manager.CreateHallAsync(), api.Time.GetUtcNow().AddDays(4)));
        var (_, onSaleId) = await manager.ReadyToSellAsync(api.Time.GetUtcNow());
        await manager.PutOnSaleAsync(onSaleId);
        var onSale = await manager.GetPerformanceAsync(onSaleId);

        using var moved = await PatchAsync(manager, draft.PerformanceId, Move(draft));
        using var refused = await PatchAsync(manager, onSaleId, Move(onSale));

        await moved.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal(draft.StartsAt.AddDays(1), (await moved.ReadAsync<PerformanceResponse>()).StartsAt);
        await refused.AssertProblemAsync(HttpStatusCode.Conflict, "performances.not-draft");
    }

    [Fact]
    public async Task A_move_onto_a_performance_scheduled_at_the_same_moment_is_a_conflict_and_moves_nothing()
    {
        using var manager = api.Manager();
        var hallId = await manager.CreateHallAsync();
        var draft = await manager.GetPerformanceAsync(
            await manager.ScheduleAsync(hallId, api.Time.GetUtcNow().AddDays(4)));
        api.ConcurrentWrites.BeforeSchedulingIn(hallId);

        using var response = await PatchAsync(manager, draft.PerformanceId, Move(draft));

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "concurrency.conflict");
        Assert.Equal(draft.StartsAt, (await manager.GetPerformanceAsync(draft.PerformanceId)).StartsAt);
    }

    // The test values are the JSON the client read, as it read it.
    private static string Move(PerformanceResponse current) =>
        $$"""
        [{"op":"test","path":"/startsAt","value":{{Json(current.StartsAt)}}},{"op":"replace","path":"/startsAt","value":{{Json(current.StartsAt.AddDays(1))}}},
         {"op":"test","path":"/endsAt","value":{{Json(current.EndsAt)}}},{"op":"replace","path":"/endsAt","value":{{Json(current.EndsAt.AddDays(1))}}}]
        """;

    private static string Json(DateTimeOffset value) => JsonSerializer.Serialize(value, CatalogJson.Options);
}
