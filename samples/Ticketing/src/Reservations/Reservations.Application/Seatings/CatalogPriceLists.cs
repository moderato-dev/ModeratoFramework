using Catalog.Application.Contracts.Performances;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using CatalogPerformanceId = Catalog.Domain.Shared.Performances.PerformanceId;
using CatalogState = Catalog.Domain.Shared.Performances.PerformanceState;

namespace Reservations.Application.Seatings;

public sealed class CatalogPriceLists(
    ICatalogPerformances catalog
)
{
    public async Task<CatalogPriceList?> GetAsync(PerformanceId performanceId, CancellationToken cancellationToken)
    {
        var priceList = await catalog.GetPriceListAsync(
            new CatalogPerformanceId(performanceId.Value),
            cancellationToken);
        if (priceList.IsFailure)
            return null;

        var prices = BasePrices.From(priceList.Value.Prices.Select(price =>
            new BasePrice(price.Zone, Enum.Parse<TicketType>(price.TicketType.ToString()), price.PriceInCents)));
        var closedReason = priceList.Value.State switch
        {
            CatalogState.Cancelled => SalesClosedReason.Cancelled,
            CatalogState.Completed => SalesClosedReason.Completed,
            _ => (SalesClosedReason?)null,
        };
        return new CatalogPriceList(prices, priceList.Value.State == CatalogState.OnSale, closedReason);
    }
}
