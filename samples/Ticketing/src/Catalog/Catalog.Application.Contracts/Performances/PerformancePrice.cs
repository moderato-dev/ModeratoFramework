using Catalog.Application.Contracts.Performances.Responses;
using Catalog.Domain.Shared.Performances;

namespace Catalog.Application.Contracts.Performances;

/// <summary>
/// The price of one ticket type in one zone, in euro cents (in events and <see cref="PerformancePriceList"/>).
/// </summary>
/// <param name="Zone">The zone.</param>
/// <param name="TicketType">The ticket type (serialised as its name, <c>"Adult"</c>).</param>
/// <param name="PriceInCents">The price in euro cents.</param>
public sealed record PerformancePrice(string Zone, TicketType TicketType, int PriceInCents);
