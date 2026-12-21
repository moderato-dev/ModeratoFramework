using Reservations.Domain.Shared.Orders;

namespace Reservations.Domain.Seatings;

/// <summary>
/// Catalog's price list of a performance on sale (every zone × ticket type), read when seats are held or the seat map
/// is shown.
/// </summary>
public sealed class BasePrices
{
    private readonly Dictionary<(string Zone, TicketType TicketType), int> _prices;

    private BasePrices(IEnumerable<BasePrice> prices) =>
        _prices = prices.ToDictionary(price => (price.Zone, price.TicketType), price => price.PriceInCents);

    /// <summary>Every price.</summary>
    public IReadOnlyList<BasePrice> All =>
        [.. _prices.Select(price => new BasePrice(price.Key.Zone, price.Key.TicketType, price.Value))];

    /// <summary>The prices as Catalog gave them.</summary>
    /// <param name="prices">The prices.</param>
    /// <returns>The price list.</returns>
    public static BasePrices From(IEnumerable<BasePrice> prices) =>
        new(prices ?? throw new ArgumentNullException(nameof(prices)));

    /// <summary>The base price of <paramref name="ticketType"/> in <paramref name="zone"/>.</summary>
    /// <param name="zone">The zone.</param>
    /// <param name="ticketType">The ticket type.</param>
    /// <returns>The price in cents.</returns>
    /// <exception cref="InvalidOperationException">A price list on sale is complete: a missing price is a
    /// bug.</exception>
    public int PriceOf(string zone, TicketType ticketType) =>
        _prices.TryGetValue((zone, ticketType), out var price)
            ? price
            : throw new InvalidOperationException(
                $"The price list has no {ticketType} price in zone {zone}; a performance on sale has a complete price "
                + "list.");
}
