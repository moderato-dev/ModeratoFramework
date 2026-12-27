using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Results;

namespace Catalog.Domain.Performances;

public sealed record Price
{
    private Price(string zoneName, TicketType ticketType, int amountInCents)
    {
        ZoneName = zoneName;
        TicketType = ticketType;
        AmountInCents = amountInCents;
    }

    public string ZoneName { get; }

    public TicketType TicketType { get; }

    public int AmountInCents { get; private set; }

    public static Result<Price, PerformanceErrors.InvalidPrice> Create(
        string zoneName,
        TicketType ticketType,
        int amountInCents)
    {
        if (string.IsNullOrWhiteSpace(zoneName))
            return new PerformanceErrors.InvalidPrice(PriceProblem.NoZone);

        if (amountInCents is < 0 or > PerformanceConstants.MaxPriceInCents)
            return new PerformanceErrors.InvalidPrice(PriceProblem.OutOfRange);

        return new Price(zoneName, ticketType, amountInCents);
    }

    public static Price FromStorage(string zoneName, TicketType ticketType, int amountInCents) =>
        new(zoneName, ticketType, amountInCents);

    internal bool IsForSameTicketAs(Price other) => ZoneName == other.ZoneName && TicketType == other.TicketType;

    internal void ChangeAmountTo(Price other) => AmountInCents = other.AmountInCents;
}
