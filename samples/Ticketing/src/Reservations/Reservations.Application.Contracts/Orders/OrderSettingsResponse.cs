namespace Reservations.Application.Contracts.Orders;

/// <summary>The order settings that apply to this tenant now.</summary>
public sealed record OrderSettingsResponse
{
    /// <summary>The most seats one order can hold.</summary>
    /// <example>8</example>
    public required int MaxSeatsPerOrder { get; init; }
}
