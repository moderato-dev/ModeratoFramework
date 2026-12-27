using System.Net;
using Catalog.Application.Contracts.Performances.Events;
using Catalog.Domain.Shared.Performances;
using Catalog.IntegrationTests.Fixtures;
using Moderato.Testing.Integration;

namespace Catalog.IntegrationTests.Performances;

[Trait("Category", "slow")]
public sealed class PutPerformanceOnSaleOverHttp(
    CatalogApi api
) : IClassFixture<CatalogApi>
{
    private static string Route(PerformanceId performanceId) =>
        $"/api/catalog/performances/{performanceId}/put-on-sale";

    [Fact]
    public async Task A_draft_with_a_complete_price_list_goes_on_sale()
    {
        using var manager = api.Manager();
        var (_, performanceId) = await manager.ReadyToSellAsync(api.Time.GetUtcNow());

        using var response = await manager.SendAsync(HttpMethod.Post, Route(performanceId));

        await response.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(PerformanceState.OnSale, (await manager.GetPerformanceAsync(performanceId)).State);
    }

    [Fact]
    public async Task An_incomplete_price_list_is_a_business_rule_translated_for_the_caller()
    {
        using var manager = api.Manager();
        var performanceId = await manager.ScheduleAsync(
            await manager.CreateHallAsync(),
            api.Time.GetUtcNow().AddDays(2));
        manager.DefaultRequestHeaders.AcceptLanguage.ParseAdd("nl");

        using var response = await manager.SendAsync(HttpMethod.Post, Route(performanceId));

        var problem = await response.AssertProblemAsync(
            HttpStatusCode.UnprocessableEntity,
            "performances.price-list-incomplete");
        Assert.Equal((8, 8), (problem.GetParameter<int>("missing"), problem.GetParameter<int>("required")));
        Assert.Equal("De prijslijst is onvolledig: 8 van 8 prijzen ontbreken.", problem.Detail);
    }

    [Fact]
    public async Task Putting_on_sale_publishes_the_event_in_the_outbox_with_tenant_trace_and_audit_scope()
    {
        using var manager = api.Manager();
        var (hallId, performanceId) = await manager.ReadyToSellAsync(api.Time.GetUtcNow());

        await manager.PutOnSaleAsync(performanceId);

        var row = Assert.Single(
            await CatalogTables.ReadOutboxAsync(api.Database.ConnectionString, performanceId.ToString()),
            message => message.Type == PerformancePutOnSaleIntegrationEvent.MessageType);
        Assert.Equal("catalog", row.Source);
        Assert.Equal(CatalogApi.Acme, row.HeaderValues["tenant-id"]);
        Assert.Contains(row.HeaderValues.Keys, key => key.Contains("trace", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(row.HeaderValues.Keys, key => key.Contains("audit", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(hallId.Value, row.BodyJson.GetProperty("hallId").GetGuid());
        Assert.Equal(8, row.BodyJson.GetProperty("seats").GetArrayLength());
        Assert.Equal(8, row.BodyJson.GetProperty("prices").GetArrayLength());
    }

    [Fact]
    public async Task Putting_on_sale_is_audited_in_its_scope_with_the_change_of_state()
    {
        using var manager = api.Manager();
        var (_, performanceId) = await manager.ReadyToSellAsync(api.Time.GetUtcNow());

        await manager.PutOnSaleAsync(performanceId);

        var record = (await CatalogTables.ReadOutboxAsync(
            api.Database.ConnectionString,
            $"performance:{performanceId.Value}"))
            .Where(row => row.Type == "catalog.audit-recorded.v1").Select(row => row.BodyJson)
            .Single(body => body.GetProperty("scopeKey").GetString() == "audit.performances.put-on-sale");
        Assert.Equal(
            ("changed", $"manager@{CatalogApi.Acme}"),
            (record.GetProperty("action").GetString(), record.GetProperty("userId").GetString()));
        var state = record.GetProperty("changes").EnumerateArray().Single(
            change => change.GetProperty("field").GetString() == "state");
        Assert.Equal(
            ("Draft", "OnSale"),
            (
                state.GetProperty("oldValue").GetProperty("value").GetString(),
                state.GetProperty("newValue").GetProperty("value").GetString()));
    }

    [Fact]
    public async Task Another_tenants_performance_does_not_exist()
    {
        using var acme = api.Manager(CatalogApi.Acme);
        var (_, performanceId) = await acme.ReadyToSellAsync(api.Time.GetUtcNow());
        using var globex = api.Manager(CatalogApi.Globex);

        using var response = await globex.SendAsync(HttpMethod.Post, Route(performanceId));

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "performances.not-found");
    }
}
