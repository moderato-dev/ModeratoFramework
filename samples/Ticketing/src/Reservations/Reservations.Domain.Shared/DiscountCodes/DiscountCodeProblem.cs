namespace Reservations.Domain.Shared.DiscountCodes;

/// <summary>Why a discount code does not apply to an order.</summary>
public enum DiscountCodeProblem
{
    /// <summary>Deactivated.</summary>
    Inactive,

    /// <summary>Its validity has not started.</summary>
    NotYetValid,

    /// <summary>Its validity has ended.</summary>
    Expired,

    /// <summary>Redeemed as often as allowed.</summary>
    Exhausted,

    /// <summary>Restricted to another performance.</summary>
    OtherPerformance,
}
