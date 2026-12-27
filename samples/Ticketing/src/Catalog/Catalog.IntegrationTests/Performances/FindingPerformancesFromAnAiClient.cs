using Catalog.Application.Contracts.Performances.Responses;
using Catalog.Application.Contracts;
using Catalog.IntegrationTests.Fixtures;
using ModelContextProtocol.Client;
using Moderato.Contracts;
using Moderato.Testing.Integration.Mcp;

namespace Catalog.IntegrationTests.Performances;

[Trait("Category", "slow")]
public sealed class FindingPerformancesFromAnAiClient(
    CatalogApi api
) : IClassFixture<CatalogApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_AI_client_finds_a_performance_and_reads_it()
    {
        using var manager = api.Manager();
        var hallId = await manager.CreateHallAsync();
        var performanceId = await manager.ScheduleAsync(hallId, api.Time.GetUtcNow().AddDays(1), title: "Hamlet");
        await using var ai = await ConnectAsync(CatalogApi.Acme, CatalogPermissions.Read);

        var found = await FindAsync(ai, hallId.Value);
        var read = await ai.CallToolAsync(
            "get_performance",
            new Dictionary<string, object?> { ["performanceId"] = performanceId.Value },
            cancellationToken: Cancellation);

        Assert.Equal(performanceId, Assert.Single(found.Items).PerformanceId);
        Assert.Equal("Hamlet", read.AssertAnswer<PerformanceResponse>().Title);
    }

    [Fact]
    public async Task Another_tenants_performances_are_not_found()
    {
        using var globex = api.Manager(CatalogApi.Globex);
        var hallId = await globex.CreateHallAsync();
        var performanceId = await globex.ScheduleAsync(hallId, api.Time.GetUtcNow().AddDays(1));
        await using var ai = await ConnectAsync(CatalogApi.Acme, CatalogPermissions.Read);

        var found = await FindAsync(ai, hallId.Value);
        var read = await ai.CallToolAsync(
            "get_performance",
            new Dictionary<string, object?> { ["performanceId"] = performanceId.Value },
            cancellationToken: Cancellation);

        Assert.Empty(found.Items);
        read.AssertError("performances.not-found");
    }

    [Fact]
    public async Task Without_the_permission_the_tools_are_refused()
    {
        await using var ai = await ConnectAsync(CatalogApi.Acme);

        await ai.AssertRefusedAsync("find_performances", Cancellation);
    }

    private static async Task<PagedResult<PerformanceListItem>> FindAsync(McpClient ai, Guid hallId)
    {
        var answer = await ai.CallToolAsync(
            "find_performances",
            new Dictionary<string, object?> { ["query"] = new { hallId } },
            cancellationToken: Cancellation);
        return answer.AssertAnswer<PagedResult<PerformanceListItem>>();
    }

    private Task<McpClient> ConnectAsync(string tenant, params string[] permissions) =>
        api.Client(tenant, "reader-1", permissions).ConnectMcpAsync(
            McpTestClientExtensions.ModuleEndpoint,
            Cancellation);
}
