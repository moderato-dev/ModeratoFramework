using Moderato.Contracts;

namespace Reservations.Application.Contracts.Orders.Responses;

/// <summary>The order settings that apply to this tenant now.</summary>
public sealed record OrderSettingsResponse
{
    /// <summary>The most seats one order can hold.</summary>
    /// <example>8</example>
    public required int MaxSeatsPerOrder { get; init; }

    /// <summary>The highest value this tenant may set.</summary>
    /// <example>10</example>
    public required int HighestMaxSeatsPerOrder { get; init; }

    /// <summary>Who set the maximum, and who locked it.</summary>
    public required SettingOrigin MaxSeatsPerOrderOrigin { get; init; }
}
