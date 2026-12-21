using Reservations.Domain.Shared.Orders;

namespace Reservations.Domain.Orders;

public static class DiscountPolicy
{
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

    public static int AmountOf(int subtotalInCents, int percentage)
    {
        var amount = (int)Math.Round(subtotalInCents * percentage / 100m, 0, MidpointRounding.AwayFromZero);
        var maximum = subtotalInCents - (int)Math.Ceiling(
            subtotalInCents * OrderConstants.MinimumTotalPercentage / 100m);
        return Math.Min(amount, maximum);
    }
}
