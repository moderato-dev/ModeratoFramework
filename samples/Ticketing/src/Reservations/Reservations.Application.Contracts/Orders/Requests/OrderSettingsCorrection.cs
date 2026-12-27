using System.Text.Json.Serialization;

namespace Reservations.Application.Contracts.Orders.Requests;

/// <summary>What happens to the value of a tenant that a lower limit no longer allows.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<OrderSettingsCorrection>))]
public enum OrderSettingsCorrection
{
    /// <summary>The value becomes the highest one still allowed.</summary>
    Nearest,

    /// <summary>The tenant follows the platform again.</summary>
    Reset,
}
