namespace Catalog.Domain.Halls;

/// <summary>A row of seats in a zone; its seats in order.</summary>
/// <param name="Label">The row's label (<c>A</c>).</param>
/// <param name="Seats">The seat labels, unique within the hall (<c>A1</c>).</param>
public sealed record SeatRow(string Label, IReadOnlyList<string> Seats);
