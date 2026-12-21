namespace Catalog.Domain.Halls;

public sealed record SeatRow(string Label, IReadOnlyList<string> Seats);
