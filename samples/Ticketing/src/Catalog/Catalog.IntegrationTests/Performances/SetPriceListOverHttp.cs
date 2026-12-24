using System.Net;
using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.IntegrationTests.Fixtures;
using Moderato.Testing.Integration;

namespace Catalog.IntegrationTests.Performances;

[Trait("Category", "slow")]
public sealed class SetPriceListOverHttp(
    CatalogApi api
) : IClassFixture<CatalogApi>
{
    private async Task<PerformanceId> DraftAsync(HttpClient manager) =>
        await manager.ScheduleAsync(await manager.CreateHallAsync(), api.Time.GetUtcNow().AddDays(5));

    [Fact]
    public async Task A_draft_gets_its_price_list_and_a_new_ETag()
    {
        using var manager = api.Manager();
        var performanceId = await DraftAsync(manager);

        using var response = await manager.SetPricesAsync(performanceId, 1, CatalogCalls.CompletePrices());

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal("\"2\"", response.AssertETag().Tag);
        var performance = await response.ReadAsync<PerformanceResponse>();
        Assert.Equal(8, performance.Prices.Count);
        Assert.Contains(
            performance.Prices,
            p => p is { Zone: "Balcony", TicketType: TicketType.Senior, PriceInCents: 1800 });
    }

    [Fact]
    public async Task A_price_list_naming_a_zone_and_ticket_type_twice_is_a_validation_problem_on_the_prices()
    {
        using var manager = api.Manager();
        var performanceId = await DraftAsync(manager);
        TicketPrice adult = new() { Zone = "Stalls", TicketType = TicketType.Adult, PriceInCents = 2500 };

        using var response = await manager.SetPricesAsync(
            performanceId,
            1,
            [adult, adult with { PriceInCents = 2000 }]);

        await response.AssertValidationProblemAsync("Prices");
    }

    [Fact]
    public async Task A_price_for_a_zone_the_hall_does_not_have_is_a_business_rule()
    {
        using var manager = api.Manager();
        var performanceId = await DraftAsync(manager);

        using var response = await manager.SetPricesAsync(performanceId, 1,
            [new() { Zone = "Gallery", TicketType = TicketType.Adult, PriceInCents = 900 }]);

        var problem = await response.AssertProblemAsync(
            HttpStatusCode.UnprocessableEntity,
            "performances.zone-unknown");
        Assert.Equal("The hall has no zone named Gallery.", problem.Detail);
    }

    [Fact]
    public async Task Setting_with_a_stale_version_is_412_and_without_If_Match_428()
    {
        using var manager = api.Manager();
        var performanceId = await DraftAsync(manager);

        using var stale = await manager.SetPricesAsync(performanceId, 5, CatalogCalls.CompletePrices());
        using var missing = await manager.SendAsync(
            HttpMethod.Put,
            $"/api/catalog/performances/{performanceId}/price-list",
            new SetPriceListRequest { Prices = CatalogCalls.CompletePrices() });

        await stale.AssertProblemAsync(HttpStatusCode.PreconditionFailed, "concurrency.stale-version");
        await missing.AssertProblemAsync(HttpStatusCode.PreconditionRequired, "precondition.if-match-required");
    }

    [Fact]
    public async Task A_change_saved_by_someone_else_between_load_and_save_is_a_409_conflict()
    {
        using var manager = api.Manager();
        var performanceId = await DraftAsync(manager);
        api.ConcurrentWrites.Before(performanceId);

        using var response = await manager.SetPricesAsync(performanceId, 1, CatalogCalls.CompletePrices());

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "concurrency.conflict");
        var stored = await manager.GetPerformanceAsync(performanceId);
        Assert.Equal(("Swan Lake (changed meanwhile)", 0), (stored.Title, stored.Prices.Count));
    }

    [Fact]
    public async Task The_price_list_of_a_performance_on_sale_is_fixed()
    {
        using var manager = api.Manager();
        var (_, performanceId) = await manager.ReadyToSellAsync(api.Time.GetUtcNow());
        await manager.PutOnSaleAsync(performanceId);

        using var response = await manager.SetPricesAsync(performanceId, 3, []);

        var problem = await response.AssertProblemAsync(HttpStatusCode.Conflict, "performances.not-draft");
        Assert.Equal("The performance is on sale: its prices and times are fixed.", problem.Detail);
    }
}
