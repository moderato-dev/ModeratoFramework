using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Halls.Errors;
using Moderato.Domain;
using Moderato.Results;

namespace Catalog.Domain.Halls;

/// <summary>A hall of the organiser: a name and a seating layout. Performances are scheduled in it.</summary>
public sealed class Hall : AggregateRoot
{
    private readonly List<SeatInZone> _seats = [];
    private HallLayout? _layout;

#pragma warning disable CS8618 // EF Core binds this one and sets every mapped member (ADR-0050).
    private Hall()
    {
    }
#pragma warning restore CS8618

    private Hall(HallId id, HallName name, HallLayout layout, long version) : base(version)
    {
        Id = id;
        Name = name;
        Use(layout);
    }

    /// <summary>The hall's ID.</summary>
    public HallId Id { get; private set; }

    /// <summary>The hall's name.</summary>
    public HallName Name { get; private set; }

    /// <summary>The seating.</summary>
    public HallLayout Layout => _layout ??= HallLayout.FromSeats(_seats);

    /// <summary>
    /// Every seat with its zone and row, in layout order: the stored shape of <see cref="Layout"/> (one row per seat).
    /// </summary>
    public IReadOnlyList<SeatInZone> Seats => _seats;

    /// <summary>The number of seats.</summary>
    public int Capacity { get; private set; }

    /// <summary>Creates a hall.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="layout">Its seating.</param>
    /// <param name="time">The clock (for the time-ordered ID).</param>
    /// <returns>The new hall, version 0.</returns>
    public static Hall Create(HallName name, HallLayout layout, TimeProvider time) =>
        new(HallId.New(time), name, layout, version: 0);

    /// <summary>Rebuilds a stored hall without checks.</summary>
    /// <param name="id">ID.</param>
    /// <param name="name">Name.</param>
    /// <param name="layout">Layout.</param>
    /// <param name="version">Stored version.</param>
    /// <returns>The hall.</returns>
    public static Hall FromStorage(HallId id, HallName name, HallLayout layout, long version) =>
        new(id, name, layout, version);

    /// <summary>
    /// Replaces the seating; not while performances are still to come in the hall (their seats and prices depend on
    /// it).
    /// </summary>
    /// <param name="layout">The new seating.</param>
    /// <param name="futurePerformances">Performances in this hall that are not over and not cancelled.</param>
    /// <returns>Success, or why the layout stays.</returns>
    public Result<HallErrors.HasFuturePerformances> ChangeLayout(HallLayout layout, int futurePerformances)
    {
        if (futurePerformances > 0)
            return new HallErrors.HasFuturePerformances(futurePerformances);

        Use(layout);
        return Result.Ok();
    }

    private void Use(HallLayout layout)
    {
        _layout = layout;
        _seats.Clear();
        _seats.AddRange(layout.Seats);
        Capacity = layout.Capacity;
    }
}
