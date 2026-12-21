namespace Catalog.Domain.Halls;

public sealed record Zone(string Name, IReadOnlyList<SeatRow> Rows);
