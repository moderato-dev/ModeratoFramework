using System.Net;
using Moderato.Testing.Integration;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.IntegrationTests.Fixtures;

namespace Reservations.IntegrationTests.DiscountCodes;

[Trait("Category", "slow")]
public sealed class DeactivateDiscountCodeOverHttp(
    ReservationsApi api
) : IClassFixture<ReservationsApi>
{
    private static string Route(DiscountCodeId discountCodeId) =>
        $"/api/reservations/discount-codes/{discountCodeId}/deactivate";

    [Fact]
    public async Task A_deactivated_code_no_longer_applies_and_deactivating_again_changes_nothing()
    {
        var performanceId = await api.OnSaleAsync();
        var code = await api.CreateCodeAsync(ReservationsCalls.UniqueCode("STOP"));
        using var marketing = api.Marketing();
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S1");

        using var first = await marketing.SendAsync(HttpMethod.Post, Route(code.DiscountCodeId));
        using var again = await marketing.SendAsync(HttpMethod.Post, Route(code.DiscountCodeId));
        using var applied = await customer.ApplyCodeAsync(placed.OrderId, code.Code);

        await first.AssertStatusAsync(HttpStatusCode.NoContent);
        await again.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(
            "inactive",
            (await applied.AssertProblemAsync(
                HttpStatusCode.UnprocessableEntity,
                "discount-codes.not-applicable")).GetParameter<string>("reason"));
    }

    [Fact]
    public async Task An_unknown_code_and_another_tenants_code_do_not_exist()
    {
        var globexCode = await api.CreateCodeAsync(
            ReservationsCalls.UniqueCode("GLOBEX"),
            tenant: ReservationsApi.Globex);
        using var marketing = api.Marketing();

        using var unknown = await marketing.SendAsync(HttpMethod.Post, Route(DiscountCodeId.New(api.Time)));
        using var otherTenant = await marketing.SendAsync(HttpMethod.Post, Route(globexCode.DiscountCodeId));

        await unknown.AssertProblemAsync(HttpStatusCode.NotFound, "discount-codes.not-found");
        await otherTenant.AssertProblemAsync(HttpStatusCode.NotFound, "discount-codes.not-found");
    }

    [Fact]
    public async Task Readers_are_forbidden()
    {
        var code = await api.CreateCodeAsync(ReservationsCalls.UniqueCode("READ"));
        using var reader = api.Reader();

        using var response = await reader.SendAsync(HttpMethod.Post, Route(code.DiscountCodeId));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
