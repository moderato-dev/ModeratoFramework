using Reservations.Domain.Shared.Orders;

namespace Reservations.Domain.Seatings;

public sealed class BasePrices
{
    private readonly Dictionary<(string Zone, TicketType TicketType), int> _prices;

    private BasePrices(IEnumerable<BasePrice> prices) =>
        _prices = prices.ToDictionary(price => (price.Zone, price.TicketType), price => price.PriceInCents);

    public IReadOnlyList<BasePrice> All =>
        [.. _prices.Select(price => new BasePrice(price.Key.Zone, price.Key.TicketType, price.Value))];

    public static BasePrices From(IEnumerable<BasePrice> prices) =>
        new(prices ?? throw new ArgumentNullException(nameof(prices)));

    public int PriceOf(string zone, TicketType ticketType) =>
        _prices.TryGetValue((zone, ticketType), out var price)
            ? price
            : throw new InvalidOperationException(
                $"The price list has no {ticketType} price in zone {zone}; a performance on sale has a complete price "
                + "list.");
}
