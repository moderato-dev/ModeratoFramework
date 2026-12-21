using Catalog.Domain.Shared.Performances;

namespace Catalog.Domain.Performances;

/// <summary>The price of one ticket type in one zone, in euro cents.</summary>
public sealed record Price
{
    /// <summary>
    /// A price; never negative, at most <see cref="PerformanceConstants.MaxPriceInCents"/> (the edge checks it: a
    /// violation is a bug).
    /// </summary>
    /// <param name="zoneName">The zone.</param>
    /// <param name="ticketType">The ticket type.</param>
    /// <param name="amountInCents">The amount in euro cents.</param>
    public Price(string zoneName, TicketType ticketType, int amountInCents)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(zoneName);
        ArgumentOutOfRangeException.ThrowIfNegative(amountInCents);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(amountInCents, PerformanceConstants.MaxPriceInCents);
        ZoneName = zoneName;
        TicketType = ticketType;
        AmountInCents = amountInCents;
    }

    /// <summary>The zone.</summary>
    public string ZoneName { get; }

    /// <summary>The ticket type.</summary>
    public TicketType TicketType { get; }

    /// <summary>The amount in euro cents.</summary>
    public int AmountInCents { get; }
}
