using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Halls.Errors;
using Moderato.Domain;
using Moderato.Results;

namespace Catalog.Domain.Halls;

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

    public HallId Id { get; private set; }

    public HallName Name { get; private set; }

    public HallLayout Layout => _layout ??= HallLayout.FromSeats(_seats);
    public IReadOnlyList<SeatInZone> Seats => _seats;

    public int Capacity { get; private set; }

    public static Hall Create(HallName name, HallLayout layout, TimeProvider time) =>
        new(HallId.New(time), name, layout, version: 0);

    public static Hall FromStorage(HallId id, HallName name, HallLayout layout, long version) =>
        new(id, name, layout, version);

    public Result<HallErrors.HasFuturePerformances> ChangeLayout(HallLayout layout, int futurePerformances)
    {
        if (futurePerformances > 0)
            return new HallErrors.HasFuturePerformances(futurePerformances);

        Use(layout);
        return Result.Ok();
    }

    // Two performances planned in this hall at once: the second save conflicts.
    internal void ScheduleChanged() => MarkChanged();

    private void Use(HallLayout layout)
    {
        _layout = layout;
        _seats.Clear();
        _seats.AddRange(layout.Seats);
        Capacity = layout.Capacity;
    }
}
