namespace Reservations.Domain.Shared.Seatings;

/// <summary>The seating's limits, shared by the domain, the contracts and the database.</summary>
public static class SeatingConstants
{
    /// <summary>At most this many seats per order.</summary>
    public const int MaxSeatsPerOrder = 8;

    /// <summary>A hold lasts this many minutes; then the seats count as free.</summary>
    public const int HoldMinutes = 15;

    /// <summary>Longest zone name (as Catalog's halls).</summary>
    public const int ZoneMaxLength = 50;

    /// <summary>Longest row or seat label (as Catalog's halls).</summary>
    public const int LabelMaxLength = 10;
}
