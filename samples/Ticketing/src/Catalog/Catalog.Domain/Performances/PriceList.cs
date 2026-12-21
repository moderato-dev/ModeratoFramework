using Catalog.Domain.Halls;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Results;

namespace Catalog.Domain.Performances;

public sealed class PriceList
{
    private PriceList(IReadOnlyList<Price> prices) => Prices = prices;
    public static PriceList Empty { get; } = new([]);

    public IReadOnlyList<Price> Prices { get; }

    public static Result<PriceList, PerformanceErrors.DuplicatePrice> Create(IEnumerable<Price> prices)
    {
        var list = prices.ToList();
        var seen = new HashSet<(string, TicketType)>();
        foreach (var price in list)
            if (!seen.Add((price.ZoneName, price.TicketType)))
                return new PerformanceErrors.DuplicatePrice(price.ZoneName, price.TicketType);
        return new PriceList(list);
    }

    public static PriceList FromStorage(IReadOnlyList<Price> prices) => new(prices);

    public string? FirstUnknownZone(HallLayout layout)
    {
        return Prices.Select(price => price.ZoneName).FirstOrDefault(zone => !layout.HasZone(zone));
    }

    public int MissingFor(HallLayout layout)
    {
        return layout.ZoneNames.Sum(zone => Enum.GetValues<TicketType>().Count(type =>
            !Prices.Any(price => price.ZoneName == zone && price.TicketType == type)));
    }

    public static int RequiredFor(HallLayout layout) =>
        (layout ?? throw new ArgumentNullException(
            nameof(layout))).ZoneNames.Count * Enum.GetValues<TicketType>().Length;
}
