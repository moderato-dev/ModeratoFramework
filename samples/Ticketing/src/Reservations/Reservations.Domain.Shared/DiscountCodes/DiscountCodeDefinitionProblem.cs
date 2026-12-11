namespace Reservations.Domain.Shared.DiscountCodes;

/// <summary>What is wrong with a new discount code.</summary>
public enum DiscountCodeDefinitionProblem
{
    /// <summary>The code is not 3–32 letters, digits and inner hyphens.</summary>
    CodeInvalid,

    /// <summary>The percentage is not between 1 and 100.</summary>
    PercentageOutOfRange,

    /// <summary>The validity does not end after it starts.</summary>
    ValidityInvalid,

    /// <summary>The maximum of redemptions is not between 1 and the limit.</summary>
    MaxRedemptionsOutOfRange,
}
