using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Seatings;

public sealed record CatalogPriceList(BasePrices Prices, bool IsOnSale, SalesClosedReason? ClosedReason);
