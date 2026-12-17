using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Seatings;

/// <summary>Catalog's price list of a performance, translated to Reservations' terms.</summary>
/// <param name="Prices">The base prices.</param>
/// <param name="IsOnSale">Whether Catalog has it on sale.</param>
/// <param name="ClosedReason">Why it is no longer on sale (cancelled or completed), or <see langword="null"/>.</param>
public sealed record CatalogPriceList(BasePrices Prices, bool IsOnSale, SalesClosedReason? ClosedReason);
