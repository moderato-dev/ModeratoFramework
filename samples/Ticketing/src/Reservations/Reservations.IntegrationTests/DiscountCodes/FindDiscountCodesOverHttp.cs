using System.Net;
using Moderato.Contracts;
using Moderato.Testing.Integration;
using Reservations.Application.Contracts.DiscountCodes.Queries;
using Reservations.Application.Contracts.DiscountCodes.Responses;
using Reservations.IntegrationTests.Fixtures;

namespace Reservations.IntegrationTests.DiscountCodes;

[Trait("Category", "slow")]
public sealed class FindDiscountCodesOverHttp(
    ReservationsApi api
) : IClassFixture<ReservationsApi>
{
    private const string Route = "/api/reservations/discount-codes";

    [Fact]
    public async Task Codes_are_found_by_prefix_and_activity_in_code_order()
    {
        var prefix = $"F{Guid.NewGuid():N}"[..8].ToUpperInvariant();
        var beta = await api.CreateCodeAsync($"{prefix}-BETA");
        var alpha = await api.CreateCodeAsync($"{prefix}-ALPHA");
        var gone = await api.CreateCodeAsync($"{prefix}-GONE");
        using var marketing = api.Marketing();
        using var deactivated = await marketing.SendAsync(
            HttpMethod.Post,
            $"/api/reservations/discount-codes/{gone.DiscountCodeId}/deactivate");

        using var all = await marketing.QueryAsync(
            Route,
            new FindDiscountCodesQuery { CodeStartsWith = ReservationsCalls.LowerCase(prefix) });
        using var active = await marketing.QueryAsync(
            Route,
            new FindDiscountCodesQuery { CodeStartsWith = prefix, IsActive = true });

        Assert.Equal(
            [alpha.Code, beta.Code, gone.Code],
            (await all.ReadAsync<PagedResult<DiscountCodeListItem>>()).Items.Select(item => item.Code));
        Assert.Equal(
            [alpha.Code, beta.Code],
            (await active.ReadAsync<PagedResult<DiscountCodeListItem>>()).Items.Select(item => item.Code));
    }

    [Fact]
    public async Task A_code_for_one_performance_names_it_and_a_code_for_every_performance_does_not()
    {
        var prefix = $"T{Guid.NewGuid():N}"[..8].ToUpperInvariant();
        await api.CreateCodeAsync($"{prefix}-ALL");
        await api.CreateCodeAsync($"{prefix}-ONE", performanceId: await api.OnSaleAsync());
        using var reader = api.Reader();

        using var response = await reader.QueryAsync(Route, new FindDiscountCodesQuery { CodeStartsWith = prefix });

        Assert.Equal(
            [null, "Swan Lake"],
            (await response.ReadAsync<PagedResult<DiscountCodeListItem>>()).Items.Select(c => c.PerformanceTitle));
    }

    [Fact]
    public async Task Readers_find_codes_but_never_another_tenants()
    {
        var globexCode = await api.CreateCodeAsync(
            ReservationsCalls.UniqueCode("HIDDEN"),
            tenant: ReservationsApi.Globex);
        using var reader = api.Reader();

        using var response = await reader.QueryAsync(
            Route,
            new FindDiscountCodesQuery { CodeStartsWith = globexCode.Code });

        Assert.Empty((await response.ReadAsync<PagedResult<DiscountCodeListItem>>()).Items);
    }

    [Fact]
    public async Task Customers_are_forbidden()
    {
        using var customer = api.Customer();

        using var response = await customer.QueryAsync(Route, new FindDiscountCodesQuery());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
