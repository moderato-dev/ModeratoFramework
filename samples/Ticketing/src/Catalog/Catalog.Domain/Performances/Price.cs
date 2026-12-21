using Catalog.Domain.Shared.Performances;

namespace Catalog.Domain.Performances;

public sealed record Price
{
    public Price(string zoneName, TicketType ticketType, int amountInCents)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(zoneName);
        ArgumentOutOfRangeException.ThrowIfNegative(amountInCents);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(amountInCents, PerformanceConstants.MaxPriceInCents);
        ZoneName = zoneName;
        TicketType = ticketType;
        AmountInCents = amountInCents;
    }

    public string ZoneName { get; }

    public TicketType TicketType { get; }

    public int AmountInCents { get; }
}
