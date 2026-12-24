using Catalog.Domain.Shared.Performances;

namespace Catalog.Domain.Performances;

public sealed record Price
{
    public Price(string zoneName, TicketType ticketType, int amountInCents)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(zoneName);
        ZoneName = zoneName;
        TicketType = ticketType;
        ChangeAmount(amountInCents);
    }

    public string ZoneName { get; }

    public TicketType TicketType { get; }

    public int AmountInCents { get; private set; }

    internal bool IsForSameTicketAs(Price other) => ZoneName == other.ZoneName && TicketType == other.TicketType;

    internal void ChangeAmount(int amountInCents)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amountInCents);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(amountInCents, PerformanceConstants.MaxPriceInCents);
        AmountInCents = amountInCents;
    }
}
