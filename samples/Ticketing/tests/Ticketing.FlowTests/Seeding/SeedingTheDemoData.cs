using System.Net;
using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Shared.Performances;
using Microsoft.AspNetCore.Http;
using Moderato.Contracts;
using Moderato.Testing.Integration;
using Reservations.Application.Contracts.DiscountCodes;
using Reservations.Application.Contracts.Seatings;
using Ticketing.FlowTests.Fixtures;
using Ticketing.Host.Seeding;
using ReservationsPerformanceId = Reservations.Domain.Shared.Seatings.PerformanceId;

namespace Ticketing.FlowTests.Seeding;

/// <summary>
/// <c>dotnet run --project src/Ticketing.Host -- seed</c>: demo data for a local run through the modules' own use
/// cases, per tenant a hall of three zones (60 seats), two performances on sale and discount codes; a second run
/// changes nothing.
/// </summary>
[Trait("Category", "slow")]
public sealed class SeedingTheDemoData(
    TicketingApi api
) : IClassFixture<TicketingApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_tenant_gets_two_performances_on_sale_in_a_hall_of_60_seats_with_discount_codes_once()
    {
        await DemoData.SeedAsync(api.Factory.Services, Cancellation);
        await DemoData.SeedAsync(api.Factory.Services, Cancellation);

        foreach (var tenant in new[] { TicketingApi.Acme, TicketingApi.Globex })
        {
            using var programmer = api.Programmer(tenant);
            using var office = api.BackOffice(tenant);
            using var buyer = api.Customer($"seed-check@{tenant}", tenant);
            using var found = await programmer.SendAsync(new HttpMethod(HttpMethods.Query), "/api/catalog/performances",
                new FindPerformancesQuery { State = PerformanceState.OnSale });
            var performances = (await found.ReadAsync<PagedResult<PerformanceListItem>>()).Items;
            Assert.Equal(2, performances.Count);
            foreach (var performance in performances)
            {
                using var seatMap = await buyer.SendAsync(
                    HttpMethod.Get,
                    $"/api/reservations/performances/{new ReservationsPerformanceId(performance.PerformanceId.Value)}/"
                    + "seat-map");
                await seatMap.AssertStatusAsync(HttpStatusCode.OK);
                var seats = (await seatMap.ReadAsync<SeatMapResponse>()).Seats;
                Assert.Equal((60, 3), (seats.Count, seats.Select(seat => seat.Zone).Distinct().Count()));
            }

            using var codes = await office.SendAsync(
                new HttpMethod(HttpMethods.Query),
                "/api/reservations/discount-codes",
                new FindDiscountCodesQuery());
            Assert.Equal(
                ["PREMIERE25", "WELCOME10"],
                (await codes.ReadAsync<PagedResult<DiscountCodeListItem>>()).Items.Select(code => code.Code).Order());
        }
    }
}
