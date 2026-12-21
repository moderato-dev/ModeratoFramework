namespace Reservations.Domain.Shared.DiscountCodes;

public static class DiscountCodeConstants
{
    public const string CodePattern = "^[A-Z0-9][A-Z0-9-]{1,30}[A-Z0-9]$";
    public const int CodeMaxLength = 32;
    public const int MinPercentage = 1;
    public const int MaxPercentage = 100;
    public const int MaxRedemptionsLimit = 1_000_000;
}
