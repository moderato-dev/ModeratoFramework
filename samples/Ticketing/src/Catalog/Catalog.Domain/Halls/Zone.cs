namespace Catalog.Domain.Halls;

/// <summary>A zone of a hall (one price per ticket type), with its rows.</summary>
/// <param name="Name">The zone's name, unique within the hall (<c>Stalls</c>).</param>
/// <param name="Rows">The rows, in order.</param>
public sealed record Zone(string Name, IReadOnlyList<SeatRow> Rows);
