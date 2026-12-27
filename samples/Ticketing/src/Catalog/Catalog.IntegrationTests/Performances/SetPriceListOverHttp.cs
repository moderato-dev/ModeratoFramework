using System.Net;
using System.Text.Json;
using Catalog.Application.Contracts.Performances.Requests;
using Catalog.Application.Contracts.Performances.Responses;
using Catalog.Application.Contracts.Performances;
using Catalog.Application.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Catalog.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Testing;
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
    public async Task Changing_adding_and_removing_a_price_audits_those_prices_only()
    {
        using var manager = api.Manager();
        var performanceId = await DraftAsync(manager);
        using var first = await manager.SetPricesAsync(
            performanceId,
            1,
            [Stalls(TicketType.Adult, 4500), Stalls(TicketType.Child, 2000), Stalls(TicketType.Senior, 3000)]);
        await first.AssertStatusAsync(HttpStatusCode.OK);

        using var second = await manager.SetPricesAsync(
            performanceId,
            2,
            [Stalls(TicketType.Adult, 5000), Stalls(TicketType.Child, 2000), Stalls(TicketType.Student, 2500)]);
        await second.AssertStatusAsync(HttpStatusCode.OK);

        var record = (await CatalogTables.ReadOutboxAsync(
            api.Database.ConnectionString,
            $"performance:{performanceId.Value}"))
            .Where(row => row.Type == "catalog.audit-recorded.v1").Select(row => row.BodyJson)
            .Last(body => body.GetProperty("scopeKey").GetString() == "audit.performances.price-list-set");
        var amounts = record.GetProperty("changes").EnumerateArray()
            .Where(change => change.GetProperty("field").GetString() == "prices.amountInCents")
            .Select(change => (
                change.GetProperty("row").GetProperty("action").GetString(),
                ValueOf(change, "oldValue"),
                ValueOf(change, "newValue")))
            .Order();
        Assert.Equal([("changed", "4500", "5000"), ("created", null, "2500"), ("deleted", "3000", null)], amounts);
    }

    private static TicketPrice Stalls(TicketType type, int cents) =>
        new() { Zone = "Stalls", TicketType = type, PriceInCents = cents };

    private static string? ValueOf(JsonElement change, string side) =>
        change.TryGetProperty(side, out var value) && value.ValueKind == JsonValueKind.Object
            ? value.GetProperty("value").GetString()
            : null;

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

    [Theory]
    [InlineData("Stalls", -1, PriceProblem.OutOfRange)]
    [InlineData("", 2500, PriceProblem.NoZone)]
    public async Task An_invalid_price_from_a_job_or_another_module_is_an_error_not_an_exception(
        string zone,
        int cents,
        PriceProblem expected)
    {
        using var manager = api.Manager();
        var performanceId = await DraftAsync(manager);
        await using var scope = api.TenantScope(CatalogApi.Acme);

        var result = await scope.ServiceProvider.GetRequiredService<SetPriceListHandler>().HandleAsync(
            new SetPriceListCommand(
                performanceId,
                new SetPriceListRequest
                {
                    Prices = [new() { Zone = zone, TicketType = TicketType.Adult, PriceInCents = cents }],
                },
                ExpectedVersion: 1),
            TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.AssertFailure().Is<PerformanceErrors.InvalidPrice>().Reason);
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
