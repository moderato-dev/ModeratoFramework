using Moderato.Contracts;

namespace Reservations.Application.Contracts.Orders.Responses;

/// <summary>The order settings of the platform: the default of every tenant, and what a tenant may set.</summary>
public sealed record PlatformOrderSettingsResponse
{
    /// <summary>The most seats one order can hold, for a tenant without an own value.</summary>
    /// <example>8</example>
    public required int MaxSeatsPerOrder { get; init; }

    /// <summary>Who set that default.</summary>
    public required SettingOrigin MaxSeatsPerOrderOrigin { get; init; }

    /// <summary>The most a tenant may set; none: no limit of the platform.</summary>
    /// <example>10</example>
    public required int? HighestMaxSeatsPerOrder { get; init; }

    /// <summary>Whether every tenant follows the platform and cannot change the setting.</summary>
    /// <example>false</example>
    public required bool IsLocked { get; init; }
}
