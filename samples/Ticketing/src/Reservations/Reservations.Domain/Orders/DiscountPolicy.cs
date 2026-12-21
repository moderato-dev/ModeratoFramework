using Reservations.Domain.Shared.Orders;

namespace Reservations.Domain.Orders;

/// <summary>
/// Discounts: the group discount (from 4 tickets, 10 %) or the order's discount code, whichever is larger (a tie goes
/// to the group discount, so the code is not redeemed); never both. Amount = subtotal × percentage, rounded to whole
/// cents half away from zero, at most so much that the total stays at or above 50 % of the subtotal (rounded up).
/// </summary>
public static class DiscountPolicy
{
    /// <summary>The best single discount of an order, or <see langword="null"/>.</summary>
    /// <param name="ticketCount">Tickets on the order.</param>
    /// <param name="subtotalInCents">The undiscounted total.</param>
    /// <param name="code">The discount code entered, if any.</param>
    /// <returns>The discount or <see langword="null"/>.</returns>
    public static OrderDiscount? Best(int ticketCount, int subtotalInCents, AppliedDiscountCode? code)
    {
        var group = ticketCount >= OrderConstants.GroupDiscountMinimumTickets
            ? OrderConstants.GroupDiscountPercentage
            : 0;
        if (code is not null && code.Percentage > group)
            return new OrderDiscount(
                DiscountKind.Code,
                code.Percentage,
                AmountOf(subtotalInCents, code.Percentage),
                code.DiscountCodeId);

        return group > 0 ? new OrderDiscount(DiscountKind.Group, group, AmountOf(subtotalInCents, group), null) : null;
    }

    /// <summary>The amount of a percentage off a subtotal, capped by the 50 % floor.</summary>
    /// <param name="subtotalInCents">The subtotal.</param>
    /// <param name="percentage">The percentage.</param>
    /// <returns>The amount in cents.</returns>
    public static int AmountOf(int subtotalInCents, int percentage)
    {
        var amount = (int)Math.Round(subtotalInCents * percentage / 100m, 0, MidpointRounding.AwayFromZero);
        var maximum = subtotalInCents - (int)Math.Ceiling(
            subtotalInCents * OrderConstants.MinimumTotalPercentage / 100m);
        return Math.Min(amount, maximum);
    }
}
