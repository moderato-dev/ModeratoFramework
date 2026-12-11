namespace Catalog.Domain.Halls;

/// <summary>One seat of a hall with where it is.</summary>
/// <param name="ZoneName">Its zone.</param>
/// <param name="RowLabel">Its row.</param>
/// <param name="SeatLabel">Its label, unique within the hall.</param>
public sealed record SeatInZone(string ZoneName, string RowLabel, string SeatLabel);
