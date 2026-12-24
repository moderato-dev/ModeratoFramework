using System.Net;
using Moderato.Testing.Integration;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using Reservations.IntegrationTests.Fixtures;

namespace Reservations.IntegrationTests.Seatings;

[Trait("Category", "slow")]
public sealed class GetSeatMapOverHttp(
    ReservationsApi api
) : IClassFixture<ReservationsApi>
{
    private static string Route(PerformanceId performanceId) =>
        $"/api/reservations/performances/{performanceId}/seat-map";

    [Fact]
    public async Task A_performance_put_on_sale_has_every_seat_free_at_Catalogs_base_prices()
    {
        var performanceId = await api.OnSaleAsync(seats: 8);
        using var customer = api.Customer();

        var seatMap = await customer.GetSeatMapAsync(performanceId);

        Assert.Equal(8, seatMap.Seats.Count);
        Assert.Equal(SeatingConstants.MaxSeatsPerOrder, seatMap.MaxSeatsPerOrder);
        Assert.All(
            seatMap.Seats,
            seat => Assert.Equal((SeatState.Free, "Stalls", "S"), (seat.State, seat.Zone, seat.Row)));
        Assert.Equal(
            (PriceLevel.Normal, 0, (SalesClosedReason?)null),
            (seatMap.PriceLevel, seatMap.OccupancyPercentage, seatMap.ClosedReason));
        Assert.Equal(2500, seatMap.Prices.Single(price => price.TicketType == TicketType.Adult).PriceInCents);
        Assert.Equal(1200, seatMap.Prices.Single(price => price.TicketType == TicketType.Child).PriceInCents);
    }

    [Fact]
    public async Task Held_seats_show_as_held_until_the_hold_lapses_then_as_free()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        await customer.PlaceAsync(performanceId, "S1", "S2");

        var held = await customer.GetSeatMapAsync(performanceId);
        api.Time.Advance(TimeSpan.FromMinutes(SeatingConstants.HoldMinutes) + TimeSpan.FromSeconds(1));
        var lapsed = await customer.GetSeatMapAsync(performanceId);

        Assert.Equal(
            (SeatState.Held, SeatState.Held, SeatState.Free, 25),
            (held.StateOf("S1"), held.StateOf("S2"), held.StateOf("S3"), held.OccupancyPercentage));
        Assert.Equal((SeatState.Free, 0), (lapsed.StateOf("S1"), lapsed.OccupancyPercentage));
    }

    [Fact]
    public async Task The_current_ETag_answers_not_modified_and_HEAD_has_no_body()
    {
        var performanceId = await api.OnSaleAsync();
        using var reader = api.Reader();
        using var first = await reader.SendAsync(HttpMethod.Get, Route(performanceId));
        var etag = first.AssertETag();

        using var again = await reader.SendAsync(
            HttpMethod.Get,
            Route(performanceId),
            configure: request => request.WithIfNoneMatch(etag));
        using var head = await reader.SendAsync(HttpMethod.Head, Route(performanceId));

        Assert.Equal((HttpStatusCode.NotModified, HttpStatusCode.OK), (again.StatusCode, head.StatusCode));
        Assert.Empty(await head.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_draft_an_unknown_performance_and_another_tenants_performance_have_no_seat_map()
    {
        var draft = await api.DraftAsync();
        var globexShow = await api.OnSaleAsync(tenant: ReservationsApi.Globex);
        using var customer = api.Customer();

        using var ofDraft = await customer.SendAsync(HttpMethod.Get, Route(draft));
        using var unknown = await customer.SendAsync(HttpMethod.Get, Route(new PerformanceId(Guid.CreateVersion7())));
        using var otherTenant = await customer.SendAsync(HttpMethod.Get, Route(globexShow));

        await ofDraft.AssertProblemAsync(HttpStatusCode.NotFound, "seatings.not-found");
        await unknown.AssertProblemAsync(HttpStatusCode.NotFound, "seatings.not-found");
        await otherTenant.AssertProblemAsync(HttpStatusCode.NotFound, "seatings.not-found");
    }

    [Fact]
    public async Task Without_a_reservations_permission_it_is_forbidden_and_without_a_user_unauthorized()
    {
        var performanceId = await api.OnSaleAsync();
        using var marketing = api.Marketing();
        using var anonymous = api.CreateAnonymousClient();

        using var forbidden = await marketing.SendAsync(HttpMethod.Get, Route(performanceId));
        using var unauthorized = await anonymous.SendAsync(HttpMethod.Get, Route(performanceId));

        Assert.Equal(
            (HttpStatusCode.Forbidden, HttpStatusCode.Unauthorized),
            (forbidden.StatusCode, unauthorized.StatusCode));
    }
}
