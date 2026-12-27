namespace Reservations.Application.Contracts.Orders.Requests;

/// <summary>New order settings.</summary>
public sealed record ChangeOrderSettingsRequest
{
    /// <summary>The most seats one order can hold, 1 to 50; none = follow the default again.</summary>
    /// <example>6</example>
    public int? MaxSeatsPerOrder { get; init; }
}
