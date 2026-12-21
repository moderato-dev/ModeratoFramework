namespace Reservations.Domain.Shared.DiscountCodes;

/// <summary>A discount code's limits, shared by the domain, the contracts and the database.</summary>
public static class DiscountCodeConstants
{
    /// <summary>Upper-case letters, digits and inner hyphens, 3 to 32 characters (compared upper-cased).</summary>
    public const string CodePattern = "^[A-Z0-9][A-Z0-9-]{1,30}[A-Z0-9]$";

    /// <summary>Longest code.</summary>
    public const int CodeMaxLength = 32;

    /// <summary>Smallest percentage.</summary>
    public const int MinPercentage = 1;

    /// <summary>
    /// Largest percentage (the order total never drops below half: <c>OrderConstants.MinimumTotalPercentage</c>).
    /// </summary>
    public const int MaxPercentage = 100;

    /// <summary>Most redemptions a code can allow.</summary>
    public const int MaxRedemptionsLimit = 1_000_000;
}
