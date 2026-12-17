using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Performances;

namespace Catalog.Application.Performances;

/// <summary>Contract ↔ domain shapes of a performance, shared by the performance use cases.</summary>
internal static class PerformanceMapping
{
    public static PerformanceResponse ToResponse(Performance performance) => new()
    {
        PerformanceId = performance.Id,
        HallId = performance.HallId,
        Title = performance.Title.Value,
        StartsAt = performance.Times.Start,
        EndsAt = performance.Times.End,
        State = performance.State,
        Prices = [.. performance.PriceList.Prices.Select(price =>
            new TicketPrice { Zone = price.ZoneName, TicketType = price.TicketType, PriceInCents = price.AmountInCents })],
        Version = performance.Version,
    };

    public static IReadOnlyList<PerformancePrice> ToContract(PriceList priceList) =>
        [.. priceList.Prices.Select(price => new PerformancePrice(price.ZoneName, price.TicketType, price.AmountInCents))];
}
