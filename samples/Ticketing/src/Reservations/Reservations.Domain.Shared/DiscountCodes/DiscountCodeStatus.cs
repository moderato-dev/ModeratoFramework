using System.Text.Json.Serialization;

namespace Reservations.Domain.Shared.DiscountCodes;

/// <summary>Where a discount code stands at a moment, for the back office.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<DiscountCodeStatus>))]
public enum DiscountCodeStatus
{
    /// <summary>Its validity has not started.</summary>
    Scheduled,

    /// <summary>Applicable: active, in its validity, redemptions left.</summary>
    Active,

    /// <summary>Redeemed as often as allowed.</summary>
    Exhausted,

    /// <summary>Its validity has ended.</summary>
    Expired,

    /// <summary>Deactivated by the back office.</summary>
    Deactivated,
}
