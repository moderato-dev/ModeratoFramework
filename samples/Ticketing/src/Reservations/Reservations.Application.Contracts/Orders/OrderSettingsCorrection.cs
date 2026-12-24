namespace Reservations.Application.Contracts.Orders;

/// <summary>What happens to the value of a tenant that a lower limit no longer allows.</summary>
public enum OrderSettingsCorrection
{
    /// <summary>The value becomes the highest one still allowed.</summary>
    Nearest,

    /// <summary>The tenant follows the platform again.</summary>
    Reset,
}
