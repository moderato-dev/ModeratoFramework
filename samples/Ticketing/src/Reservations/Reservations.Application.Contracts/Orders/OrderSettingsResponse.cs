namespace Reservations.Application.Contracts.Orders;

/// <summary>The order settings that apply to this tenant now.</summary>
public sealed record OrderSettingsResponse
{
    /// <summary>The most seats one order can hold.</summary>
    /// <example>8</example>
    public required int MaxSeatsPerOrder { get; init; }

    /// <summary>The highest value this tenant may set.</summary>
    /// <example>10</example>
    public required int HighestMaxSeatsPerOrder { get; init; }

    /// <summary>Whether the tenant set the value itself; otherwise it follows the platform or the app.</summary>
    /// <example>true</example>
    public required bool IsOwnValue { get; init; }

    /// <summary>Whether the platform locked the setting: show it read-only.</summary>
    /// <example>false</example>
    public required bool IsLockedByPlatform { get; init; }
}
