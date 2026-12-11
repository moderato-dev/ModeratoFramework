namespace Reservations.Domain.Shared.Orders;

/// <summary>The order's limits and discount rules, shared by the domain, the contracts and the database.</summary>
public static class OrderConstants
{
    /// <summary>Every amount is in euro cents.</summary>
    public const string Currency = "EUR";

    /// <summary>From this many tickets an order gets the group discount.</summary>
    public const int GroupDiscountMinimumTickets = 4;

    /// <summary>The group discount, in percent.</summary>
    public const int GroupDiscountPercentage = 10;

    /// <summary>A discount never takes the total below this share of the undiscounted total, in percent.</summary>
    public const int MinimumTotalPercentage = 50;

    /// <summary>Longest buyer email (RFC 5321).</summary>
    public const int BuyerEmailMaxLength = 254;

    /// <summary>Longest buyer name.</summary>
    public const int BuyerNameMaxLength = 200;

    /// <summary>Longest user ID of a customer.</summary>
    public const int CustomerIdMaxLength = 128;
}
