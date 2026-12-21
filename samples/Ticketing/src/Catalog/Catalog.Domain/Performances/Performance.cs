using Catalog.Domain.Halls;
using Catalog.Domain.Performances.Events;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Domain;
using Moderato.Results;

namespace Catalog.Domain.Performances;

/// <summary>
/// A performance in a hall: title, times and a price list per zone × ticket type. Draft → OnSale → Completed, or Cancelled
/// before it starts. Only a draft changes times or prices; it goes on sale with a complete price list before it starts.
/// </summary>
public sealed class Performance : AggregateRoot
{
    private readonly List<Price> _prices = [];
    private PriceList? _priceList;

#pragma warning disable CS8618 // EF Core binds this one and sets every mapped member (ADR-0050).
    private Performance()
    {
    }
#pragma warning restore CS8618

    private Performance(
        PerformanceId id, HallId hallId, PerformanceTitle title, PerformanceTimes times, PriceList priceList, PerformanceState state, long version)
        : base(version)
    {
        Id = id;
        HallId = hallId;
        Title = title;
        Times = times;
        Use(priceList);
        State = state;
    }

    /// <summary>The performance's ID.</summary>
    public PerformanceId Id { get; private set; }

    /// <summary>Its hall.</summary>
    public HallId HallId { get; private set; }

    /// <summary>Its title.</summary>
    public PerformanceTitle Title { get; private set; }

    /// <summary>When it takes place.</summary>
    public PerformanceTimes Times { get; private set; }

    /// <summary>Its prices.</summary>
    public PriceList PriceList => _priceList ??= PriceList.FromStorage([.. _prices]);

    /// <summary>The prices of <see cref="PriceList"/>: its stored shape (one row per zone and ticket type).</summary>
    public IReadOnlyList<Price> Prices => _prices;

    /// <summary>Where it is in its life.</summary>
    public PerformanceState State { get; private set; }

    /// <summary>Schedules a draft in a hall: in the future, clear of the hall's other performances by the turnaround.</summary>
    /// <param name="hall">The hall.</param>
    /// <param name="title">The title.</param>
    /// <param name="times">The times.</param>
    /// <param name="hallSchedule">The hall's other performances around these times (drafts and on sale).</param>
    /// <param name="time">The clock.</param>
    /// <returns>The new draft, or the rule it breaks.</returns>
    public static Result<Performance, SchedulePerformanceRuleError> Schedule(
        Hall hall, PerformanceTitle title, PerformanceTimes times, IReadOnlyCollection<ScheduledSlot> hallSchedule, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(hall);
        ArgumentNullException.ThrowIfNull(time);
        var id = PerformanceId.New(time);
        if (StartsInThePast(times, time)) return (SchedulePerformanceRuleError)new PerformanceStartNotInFutureError();
        if (FirstClash(id, times, hallSchedule) is { } clash) return (SchedulePerformanceRuleError)Overlaps(clash);
        return new Performance(id, hall.Id, title, times, PriceList.Empty, PerformanceState.Draft, version: 0);
    }

    /// <summary>Rebuilds a stored performance without checks.</summary>
    /// <param name="id">ID.</param>
    /// <param name="hallId">Hall.</param>
    /// <param name="title">Title.</param>
    /// <param name="times">Times.</param>
    /// <param name="priceList">Prices.</param>
    /// <param name="state">State.</param>
    /// <param name="version">Stored version.</param>
    /// <returns>The performance.</returns>
    public static Performance FromStorage(
        PerformanceId id, HallId hallId, PerformanceTitle title, PerformanceTimes times, PriceList priceList, PerformanceState state, long version) =>
        new(id, hallId, title, times, priceList, state, version);

    /// <summary>Replaces the price list of a draft (it may be incomplete until it goes on sale); every zone must be one of the hall's.</summary>
    /// <param name="priceList">The prices.</param>
    /// <param name="hall">The performance's hall.</param>
    /// <returns>Success, or the rule it breaks.</returns>
    public Result<SetPriceListRuleError> SetPriceList(PriceList priceList, Hall hall)
    {
        ArgumentNullException.ThrowIfNull(priceList);
        EnsureOwnHall(hall);
        if (State != PerformanceState.Draft) return (SetPriceListRuleError)new PerformanceNotDraftError(State);
        if (priceList.FirstUnknownZone(hall.Layout) is { } unknown) return (SetPriceListRuleError)new UnknownZoneError(unknown);
        Use(priceList);
        return Result.Ok();
    }

    /// <summary>Puts a draft on sale: the price list covers every zone × ticket type and it has not started; raises <see cref="PerformancePutOnSale"/>.</summary>
    /// <param name="hall">The performance's hall (its seats travel with the event).</param>
    /// <param name="time">The clock.</param>
    /// <returns>Success, or the rule it breaks.</returns>
    public Result<PutPerformanceOnSaleRuleError> PutOnSale(Hall hall, TimeProvider time)
    {
        EnsureOwnHall(hall);
        ArgumentNullException.ThrowIfNull(time);
        if (State != PerformanceState.Draft) return (PutPerformanceOnSaleRuleError)new PerformanceNotDraftError(State);
        if (Times.Start <= time.GetUtcNow()) return (PutPerformanceOnSaleRuleError)new PerformanceStartNotInFutureError();
        var missing = PriceList.MissingFor(hall.Layout);
        if (missing > 0) return (PutPerformanceOnSaleRuleError)new PriceListIncompleteError(missing, PriceList.RequiredFor(hall.Layout));

        State = PerformanceState.OnSale;
        Raise(new PerformancePutOnSale(Id, HallId, Title, Times, hall.Layout.Seats, PriceList));
        return Result.Ok();
    }

    /// <summary>Cancels a draft or a performance on sale until it starts; raises <see cref="PerformanceCancelled"/>.</summary>
    /// <param name="time">The clock.</param>
    /// <returns>Success, or the rule it breaks.</returns>
    public Result<CancelPerformanceRuleError> Cancel(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        if (IsClosed) return (CancelPerformanceRuleError)new PerformanceClosedError(State);
        var now = time.GetUtcNow();
        if (Times.Start <= now) return (CancelPerformanceRuleError)new PerformanceStartNotInFutureError();

        var wasOnSale = State == PerformanceState.OnSale;
        State = PerformanceState.Cancelled;
        Raise(new PerformanceCancelled(Id, HallId, now, wasOnSale));
        return Result.Ok();
    }

    /// <summary>Completes a performance on sale once it has ended; raises <see cref="PerformanceCompleted"/>.</summary>
    /// <param name="time">The clock.</param>
    /// <returns>Success, or the rule it breaks.</returns>
    public Result<CompletePerformanceRuleError> Complete(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        if (State != PerformanceState.OnSale) return (CompletePerformanceRuleError)new PerformanceNotOnSaleError(State);
        var now = time.GetUtcNow();
        if (now < Times.End) return (CompletePerformanceRuleError)new PerformanceNotEndedError();

        State = PerformanceState.Completed;
        Raise(new PerformanceCompleted(Id, HallId, now));
        return Result.Ok();
    }

    /// <summary>Changes the title, also while on sale; not once cancelled or completed.</summary>
    /// <param name="title">The new title.</param>
    /// <returns>Success, or why the title stays.</returns>
    public Result<PerformanceClosedError> Retitle(PerformanceTitle title)
    {
        ArgumentNullException.ThrowIfNull(title);
        if (IsClosed) return new PerformanceClosedError(State);
        Title = title;
        return Result.Ok();
    }

    /// <summary>Moves a draft to other times: in the future and clear of the hall's other performances by the turnaround.</summary>
    /// <param name="times">The new times.</param>
    /// <param name="hallSchedule">The hall's performances around the new times (this one may be among them: it is ignored).</param>
    /// <param name="time">The clock.</param>
    /// <returns>Success, or the rule it breaks.</returns>
    public Result<ReschedulePerformanceRuleError> Reschedule(PerformanceTimes times, IReadOnlyCollection<ScheduledSlot> hallSchedule, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(times);
        if (State != PerformanceState.Draft) return (ReschedulePerformanceRuleError)new PerformanceNotDraftError(State);
        if (StartsInThePast(times, time)) return (ReschedulePerformanceRuleError)new PerformanceStartNotInFutureError();
        if (FirstClash(Id, times, hallSchedule) is { } clash) return (ReschedulePerformanceRuleError)Overlaps(clash);
        Times = times;
        return Result.Ok();
    }

    private bool IsClosed => State is PerformanceState.Cancelled or PerformanceState.Completed;

    private static bool StartsInThePast(PerformanceTimes times, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(times);
        ArgumentNullException.ThrowIfNull(time);
        return times.Start <= time.GetUtcNow();
    }

    private static ScheduledSlot? FirstClash(PerformanceId id, PerformanceTimes times, IReadOnlyCollection<ScheduledSlot> hallSchedule)
    {
        ArgumentNullException.ThrowIfNull(hallSchedule);
        return hallSchedule.FirstOrDefault(slot => slot.PerformanceId != id && times.ClashesWith(slot.Times));
    }

    private static PerformanceOverlapsError Overlaps(ScheduledSlot clash) => new(clash.PerformanceId, PerformanceConstants.TurnaroundMinutes);

    private void EnsureOwnHall(Hall hall)
    {
        ArgumentNullException.ThrowIfNull(hall);
        if (hall.Id != HallId) throw new ArgumentException($"Performance {Id} is in hall {HallId}, not in hall {hall.Id}.", nameof(hall));
    }

    private void Use(PriceList priceList)
    {
        _priceList = priceList;
        _prices.Clear();
        _prices.AddRange(priceList.Prices);
    }
}
