using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Domain.Orders;

/// <summary>The discount an order gets: the best single one.</summary>
/// <param name="Kind">Group or code.</param>
/// <param name="Percentage">The percentage.</param>
/// <param name="AmountInCents">The amount taken off, after the 50 % floor.</param>
/// <param name="DiscountCodeId">The code, for <see cref="DiscountKind.Code"/>.</param>
public sealed record OrderDiscount(
    DiscountKind Kind,
    int Percentage,
    int AmountInCents,
    DiscountCodeId? DiscountCodeId);
