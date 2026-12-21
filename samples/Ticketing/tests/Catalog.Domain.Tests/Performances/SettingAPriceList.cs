using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Testing;
using static Catalog.Domain.Tests.StoredPerformances;

namespace Catalog.Domain.Tests.Performances;

public sealed class SettingAPriceList
{
    [Fact]
    public void A_draft_gets_its_price_list_also_an_incomplete_one()
    {
        var performance = Draft();
        var prices = PricesFor(("Stalls", TicketType.Adult, 2500));

        performance.SetPriceList(prices, Hall()).AssertSuccess();

        var price = Assert.Single(performance.PriceList.Prices);
        Assert.Equal(new Price("Stalls", TicketType.Adult, 2500), price);
    }

    [Fact]
    public void A_price_list_names_every_zone_and_ticket_type_once()
    {
        var error = PriceList.Create(
            [new Price("Stalls", TicketType.Child, 1000), new Price("Stalls", TicketType.Child, 1200)])
            .AssertFailure().Is<PerformanceErrors.DuplicatePrice>();

        Assert.Equal(("Stalls", TicketType.Child), (error.ZoneName, error.TicketType));
    }

    [Fact]
    public void Prices_are_in_euro_cents_and_never_negative()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Price("Stalls", TicketType.Adult, -1));
        Assert.Equal(0, new Price("Stalls", TicketType.Adult, 0).AmountInCents);
    }

    [Fact]
    public void A_price_for_a_zone_the_hall_does_not_have_is_refused()
    {
        var error = Draft().SetPriceList(
            PricesFor(("Gallery", TicketType.Adult, 900)),
            Hall()).AssertFailure().Is<PerformanceErrors.UnknownZone>();

        Assert.Equal("Gallery", error.ZoneName);
    }

    [Fact]
    public void The_price_list_cannot_change_once_the_performance_is_on_sale()
    {
        var performance = OnSale();

        var error = performance.SetPriceList(
            PricesFor(("Stalls", TicketType.Adult, 1)),
            Hall()).AssertFailure().Is<PerformanceErrors.NotDraft>();

        Assert.Equal(PerformanceState.OnSale, error.State);
        Assert.Equal(CompletePrices().Prices, performance.PriceList.Prices);
    }
}
