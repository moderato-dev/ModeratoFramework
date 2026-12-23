using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Domain.Orders;

public sealed record OrderDiscount(
    DiscountKind Kind,
    int Percentage,
    int AmountInCents,
    DiscountCodeId? DiscountCodeId
);
