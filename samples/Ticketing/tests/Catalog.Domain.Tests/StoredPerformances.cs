using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Moderato.StronglyTypedValues;

namespace Catalog.Domain.Tests;

/// <summary>Stored performances in <see cref="StoredHalls.Small"/>, valid by default; one factory per state.</summary>
internal static class StoredPerformances
{
    public static readonly PerformanceId Id = new(Guid.Parse("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48"));

    /// <summary>"Now" in every performance test: 2026-12-11 09:00 UTC.</summary>
    public static readonly DateTimeOffset Now = new(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);

    /// <summary>The default slot: tomorrow 20:00-22:00 UTC.</summary>
    public static PerformanceTimes Tomorrow() => PerformanceTimes.FromStorage(Now.AddHours(35), Now.AddHours(37));

    public static Performance Draft(PriceList? prices = null, PerformanceTimes? times = null) =>
        Stored(PerformanceState.Draft, prices ?? PriceList.Empty, times);

    public static Performance OnSale(PerformanceTimes? times = null) =>
        Stored(PerformanceState.OnSale, CompletePrices(), times);

    public static Performance Cancelled() => Stored(PerformanceState.Cancelled, CompletePrices(), null);

    public static Performance Completed() => Stored(PerformanceState.Completed, CompletePrices(), null);

    /// <summary>
    /// A price for every zone of the small hall and every ticket type: Adult 2500, Child 1200, Senior 1800, Student
    /// 1500 (Balcony 500 less).
    /// </summary>
    public static PriceList CompletePrices() => PriceList.FromStorage(
        [.. from zone in StoredHalls.SmallLayout().ZoneNames
            from type in Enum.GetValues<TicketType>()
            select new Price(zone, type, BasePrice(type) - (zone == "Balcony" ? 500 : 0))]);

    public static PriceList PricesFor(params (string Zone, TicketType Type, int Cents)[] prices) =>
        PriceList.FromStorage([.. prices.Select(p => new Price(p.Zone, p.Type, p.Cents))]);

    private static int BasePrice(TicketType type) => type switch
    {
        TicketType.Adult => 2500,
        TicketType.Child => 1200,
        TicketType.Senior => 1800,
        TicketType.Student => 1500,
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    private static Performance Stored(PerformanceState state, PriceList prices, PerformanceTimes? times) =>
        Performance.FromStorage(
            Id,
            StoredHalls.Id,
            PerformanceTitle.FromStorage("Swan Lake"),
            times ?? Tomorrow(),
            prices,
            state,
            version: 2);

    /// <summary>Another performance of the hall.</summary>
    public static ScheduledSlot Slot(DateTimeOffset start, DateTimeOffset end) =>
        new(new PerformanceId(SqlServerSequentialGuid.Create(Now)), PerformanceTimes.FromStorage(start, end));

    public static Hall Hall() => StoredHalls.Small();
}
