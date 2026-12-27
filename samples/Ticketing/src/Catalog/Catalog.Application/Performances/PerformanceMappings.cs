using System.Linq.Expressions;
using Catalog.Application.Contracts.Performances.Requests;
using Catalog.Application.Contracts.Performances.Responses;
using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Performances;

namespace Catalog.Application.Performances;

public static class PerformanceMappings
{
    public static readonly Expression<Func<Performance, PerformanceListItem>> ToListItem = p => new PerformanceListItem
    {
        PerformanceId = p.Id,
        HallId = p.HallId,
        Title = p.Title.Value,
        StartsAt = p.Times.Start,
        EndsAt = p.Times.End,
        State = p.State,
    };

    public static PerformanceResponse ToResponse(this Performance performance) => new()
    {
        PerformanceId = performance.Id,
        HallId = performance.HallId,
        Title = performance.Title.Value,
        StartsAt = performance.Times.Start,
        EndsAt = performance.Times.End,
        State = performance.State,
        Prices = [.. performance.PriceList.Prices.Select(price =>
            new TicketPrice {
                Zone = price.ZoneName,
                TicketType = price.TicketType,
                PriceInCents = price.AmountInCents
            })],
        Version = performance.Version,
    };

    public static PerformancePatch ToPatch(this Performance performance) => new()
    {
        Title = performance.Title.Value,
        StartsAt = performance.Times.Start,
        EndsAt = performance.Times.End,
    };

    public static PerformancePriceList ToPriceList(this Performance performance) =>
        new(performance.Id, performance.State, performance.PriceList.ToContract());

    public static IReadOnlyList<PerformancePrice> ToContract(this PriceList priceList) =>
        [
            .. priceList.Prices.Select(
                price => new PerformancePrice(price.ZoneName, price.TicketType, price.AmountInCents))
        ];
}
