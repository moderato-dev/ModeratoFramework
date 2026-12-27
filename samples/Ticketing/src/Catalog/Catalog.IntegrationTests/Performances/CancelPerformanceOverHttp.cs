using System.Net;
using Catalog.Application.Contracts.Performances.Events;
using Catalog.Domain.Shared.Performances;
using Catalog.IntegrationTests.Fixtures;
using Moderato.Testing.Integration;

namespace Catalog.IntegrationTests.Performances;

[Trait("Category", "slow")]
public sealed class CancelPerformanceOverHttp(
    CatalogApi api
) : IClassFixture<CatalogApi>
{
    private static string Route(PerformanceId performanceId) => $"/api/catalog/performances/{performanceId}/cancel";

    [Fact]
    public async Task A_performance_on_sale_is_cancelled_and_the_cancellation_waits_in_the_outbox()
    {
        using var manager = api.Manager();
        var (_, performanceId) = await manager.ReadyToSellAsync(api.Time.GetUtcNow());
        await manager.PutOnSaleAsync(performanceId);

        using var response = await manager.SendAsync(HttpMethod.Post, Route(performanceId));

        await response.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(PerformanceState.Cancelled, (await manager.GetPerformanceAsync(performanceId)).State);
        var row = Assert.Single(
            await CatalogTables.ReadOutboxAsync(api.Database.ConnectionString, performanceId.ToString()),
            message => message.Type == PerformanceCancelledIntegrationEvent.MessageType);
        Assert.True(row.BodyJson.GetProperty("isCancelledWhileOnSale").GetBoolean());
    }

    [Fact]
    public async Task A_cancelled_performance_cannot_be_cancelled_again()
    {
        using var manager = api.Manager();
        var performanceId = await manager.ScheduleAsync(
            await manager.CreateHallAsync(),
            api.Time.GetUtcNow().AddDays(2));
        using var first = await manager.SendAsync(HttpMethod.Post, Route(performanceId));

        using var second = await manager.SendAsync(HttpMethod.Post, Route(performanceId));

        await first.AssertStatusAsync(HttpStatusCode.NoContent);
        var problem = await second.AssertProblemAsync(HttpStatusCode.Conflict, "performances.closed");
        Assert.Equal("The performance is cancelled.", problem.Detail);
    }

    [Fact]
    public async Task Without_the_permission_it_is_forbidden_and_without_a_user_unauthorized()
    {
        using var manager = api.Manager();
        var performanceId = await manager.ScheduleAsync(
            await manager.CreateHallAsync(),
            api.Time.GetUtcNow().AddDays(2));
        using var reader = api.Reader();
        using var anonymous = api.CreateAnonymousClient();

        using var forbidden = await reader.SendAsync(HttpMethod.Post, Route(performanceId));
        using var unauthorized = await anonymous.SendAsync(HttpMethod.Post, Route(performanceId));

        Assert.Equal(
            (HttpStatusCode.Forbidden, HttpStatusCode.Unauthorized),
            (forbidden.StatusCode, unauthorized.StatusCode));
    }
}
