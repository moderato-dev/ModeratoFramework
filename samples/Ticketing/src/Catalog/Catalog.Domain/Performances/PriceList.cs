using Catalog.Domain.Halls;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Results;

namespace Catalog.Domain.Performances;

/// <summary>The prices of a performance: at most one per zone × ticket type. Complete when the hall's every zone has every ticket type.</summary>
public sealed class PriceList
{
    private PriceList(IReadOnlyList<Price> prices) => Prices = prices;

    /// <summary>No prices yet.</summary>
    public static PriceList Empty { get; } = new([]);

    /// <summary>The prices, in the order given.</summary>
    public IReadOnlyList<Price> Prices { get; }

    /// <summary>Checks a price list at the edge.</summary>
    /// <param name="prices">The prices.</param>
    /// <returns>The price list, or the first zone × ticket type named twice.</returns>
    public static Result<PriceList, DuplicatePriceError> Create(IEnumerable<Price> prices)
    {
        ArgumentNullException.ThrowIfNull(prices);
        var list = prices.ToList();
        var seen = new HashSet<(string, TicketType)>();
        foreach (var price in list)
            if (!seen.Add((price.ZoneName, price.TicketType))) return new DuplicatePriceError(price.ZoneName, price.TicketType);
        return new PriceList(list);
    }

    /// <summary>Rebuilds a stored price list without checks.</summary>
    /// <param name="prices">The stored prices.</param>
    /// <returns>The price list.</returns>
    public static PriceList FromStorage(IReadOnlyList<Price> prices) => new(prices);

    /// <summary>The first zone named that the layout does not have.</summary>
    /// <param name="layout">The hall's layout.</param>
    /// <returns>The zone name, or <see langword="null"/>.</returns>
    public string? FirstUnknownZone(HallLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return Prices.Select(price => price.ZoneName).FirstOrDefault(zone => !layout.HasZone(zone));
    }

    /// <summary>The zone × ticket type combinations of the layout without a price.</summary>
    /// <param name="layout">The hall's layout.</param>
    /// <returns>The number missing.</returns>
    public int MissingFor(HallLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return layout.ZoneNames.Sum(zone => Enum.GetValues<TicketType>().Count(type =>
            !Prices.Any(price => price.ZoneName == zone && price.TicketType == type)));
    }

    /// <summary>The zone × ticket type combinations the layout needs.</summary>
    /// <param name="layout">The hall's layout.</param>
    /// <returns>Zones × ticket types.</returns>
    public static int RequiredFor(HallLayout layout) =>
        (layout ?? throw new ArgumentNullException(nameof(layout))).ZoneNames.Count * Enum.GetValues<TicketType>().Length;
}
