namespace Reservations.Application.Contracts.Orders.Requests;

/// <summary>New order settings of the platform.</summary>
public sealed record ChangePlatformOrderSettingsRequest
{
    /// <summary>The default for every tenant, 1 to 50; none = follow the app's default again.</summary>
    /// <example>8</example>
    public int? MaxSeatsPerOrder { get; init; }

    /// <summary>The most a tenant may set, 1 to 50; none = no limit of the platform.</summary>
    /// <example>10</example>
    public int? HighestMaxSeatsPerOrder { get; init; }

    /// <summary>Whether every tenant follows the platform and cannot change the setting.</summary>
    /// <example>false</example>
    public bool IsLocked { get; init; }

    /// <summary>What to do with the tenants above the limit; required when there are any.</summary>
    /// <example>Nearest</example>
    public OrderSettingsCorrection? Correction { get; init; }
}
