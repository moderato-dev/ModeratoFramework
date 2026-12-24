using Catalog.Domain.Halls;
using Catalog.Domain.Performances.Events;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Domain;
using Moderato.Results;

namespace Catalog.Domain.Performances;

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
        PerformanceId id,
        HallId hallId,
        PerformanceTitle title,
        PerformanceTimes times,
        PriceList priceList,
        PerformanceState state,
        long version)
        : base(version)
    {
        Id = id;
        HallId = hallId;
        Title = title;
        Times = times;
        Use(priceList);
        State = state;
    }

    public PerformanceId Id { get; private set; }

    public HallId HallId { get; private set; }

    public PerformanceTitle Title { get; private set; }

    public PerformanceTimes Times { get; private set; }

    public PriceList PriceList => _priceList ??= PriceList.FromStorage([.. _prices.Select(price => price with { })]);
    public IReadOnlyList<Price> Prices => _prices;

    public PerformanceState State { get; private set; }

    public static Result<Performance, SchedulePerformanceRuleError> Schedule(
        Hall hall,
        PerformanceTitle title,
        PerformanceTimes times,
        IReadOnlyCollection<ScheduledSlot> hallSchedule,
        TimeProvider time)
    {
        var id = PerformanceId.New(time);
        if (StartsInThePast(times, time))
            return (SchedulePerformanceRuleError)new PerformanceErrors.StartNotInFuture();

        if (FirstClash(id, times, hallSchedule) is { } clash)
            return (SchedulePerformanceRuleError)Overlaps(clash);

        return new Performance(id, hall.Id, title, times, PriceList.Empty, PerformanceState.Draft, version: 0);
    }

    public static Performance FromStorage(
        PerformanceId id,
        HallId hallId,
        PerformanceTitle title,
        PerformanceTimes times,
        PriceList priceList,
        PerformanceState state,
        long version) =>
        new(id, hallId, title, times, priceList, state, version);

    public Result<SetPriceListRuleError> SetPriceList(PriceList priceList, Hall hall)
    {
        EnsureOwnHall(hall);
        if (State != PerformanceState.Draft)
            return (SetPriceListRuleError)new PerformanceErrors.NotDraft(State);

        if (priceList.FirstUnknownZone(hall.Layout) is { } unknown)
            return (SetPriceListRuleError)new PerformanceErrors.UnknownZone(unknown);

        Use(priceList);
        return Result.Ok();
    }

    public Result<PutPerformanceOnSaleRuleError> PutOnSale(Hall hall, TimeProvider time)
    {
        EnsureOwnHall(hall);
        if (State != PerformanceState.Draft)
            return (PutPerformanceOnSaleRuleError)new PerformanceErrors.NotDraft(State);

        if (Times.Start <= time.GetUtcNow())
            return (PutPerformanceOnSaleRuleError)new PerformanceErrors.StartNotInFuture();

        var missing = PriceList.MissingFor(hall.Layout);
        if (missing > 0)
            return (PutPerformanceOnSaleRuleError)new PerformanceErrors.PriceListIncomplete(
                missing,
                PriceList.RequiredFor(hall.Layout));

        State = PerformanceState.OnSale;
        Raise(new PerformancePutOnSale(Id, HallId, Title, Times, hall.Layout.Seats, PriceList));
        return Result.Ok();
    }

    public Result<CancelPerformanceRuleError> Cancel(TimeProvider time)
    {
        if (IsClosed)
            return (CancelPerformanceRuleError)new PerformanceErrors.Closed(State);

        var now = time.GetUtcNow();
        if (Times.Start <= now)
            return (CancelPerformanceRuleError)new PerformanceErrors.StartNotInFuture();

        var wasOnSale = State == PerformanceState.OnSale;
        State = PerformanceState.Cancelled;
        Raise(new PerformanceCancelled(Id, HallId, now, wasOnSale));
        return Result.Ok();
    }

    public Result<CompletePerformanceRuleError> Complete(TimeProvider time)
    {
        if (State != PerformanceState.OnSale)
            return (CompletePerformanceRuleError)new PerformanceErrors.NotOnSale(State);

        var now = time.GetUtcNow();
        if (now < Times.End)
            return (CompletePerformanceRuleError)new PerformanceErrors.NotEnded();

        State = PerformanceState.Completed;
        Raise(new PerformanceCompleted(Id, HallId, now));
        return Result.Ok();
    }

    public Result<PerformanceErrors.Closed> Retitle(PerformanceTitle title)
    {
        if (IsClosed)
            return new PerformanceErrors.Closed(State);

        Title = title;
        return Result.Ok();
    }

    public Result<ReschedulePerformanceRuleError> Reschedule(
        PerformanceTimes times,
        IReadOnlyCollection<ScheduledSlot> hallSchedule,
        TimeProvider time)
    {
        if (State != PerformanceState.Draft)
            return (ReschedulePerformanceRuleError)new PerformanceErrors.NotDraft(State);

        if (StartsInThePast(times, time))
            return (ReschedulePerformanceRuleError)new PerformanceErrors.StartNotInFuture();

        if (FirstClash(Id, times, hallSchedule) is { } clash)
            return (ReschedulePerformanceRuleError)Overlaps(clash);

        Times = times;
        return Result.Ok();
    }

    private bool IsClosed => State is PerformanceState.Cancelled or PerformanceState.Completed;

    private static bool StartsInThePast(PerformanceTimes times, TimeProvider time)
    {
        return times.Start <= time.GetUtcNow();
    }

    private static ScheduledSlot? FirstClash(
        PerformanceId id,
        PerformanceTimes times,
        IReadOnlyCollection<ScheduledSlot> hallSchedule)
    {
        return hallSchedule.FirstOrDefault(slot => slot.PerformanceId != id && times.ClashesWith(slot.Times));
    }

    private static PerformanceErrors.Overlaps Overlaps(ScheduledSlot clash) =>
        new(clash.PerformanceId, PerformanceConstants.TurnaroundMinutes);

    private void EnsureOwnHall(Hall hall)
    {
        if (hall.Id != HallId)
            throw new ArgumentException($"Performance {Id} is in hall {HallId}, not in hall {hall.Id}.", nameof(hall));
    }

    private void Use(PriceList priceList)
    {
        _prices.RemoveAll(current => !priceList.Prices.Any(current.IsForSameTicketAs));
        foreach (var price in priceList.Prices)
        {
            // The same instance is the same row: its ID, audit columns and history stay.
            if (_prices.Find(price.IsForSameTicketAs) is { } current)
                current.ChangeAmount(price.AmountInCents);
            else
                _prices.Add(price with { });
        }

        _priceList = null;
    }
}
