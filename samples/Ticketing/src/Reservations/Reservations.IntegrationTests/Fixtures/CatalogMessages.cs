using Catalog.Application.Contracts.Performances.Events;
using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using Moderato.Contracts;
using Moderato.Messaging;
using CatalogPerformanceId = Catalog.Domain.Shared.Performances.PerformanceId;
using PerformanceId = Reservations.Domain.Shared.Seatings.PerformanceId;

namespace Reservations.IntegrationTests.Fixtures;

public static class CatalogMessages
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static readonly PerformancePrice[] Prices =
    [
        new("Stalls", TicketType.Adult, 2500),
        new("Stalls", TicketType.Child, 1200),
        new("Stalls", TicketType.Senior, 1800),
        new("Stalls", TicketType.Student, 1500),
    ];

    public static async Task<PerformanceId> OnSaleAsync(
        this ReservationsApi api,
        int seats = 8,
        TimeSpan? startsIn = null,
        string tenant = ReservationsApi.Acme,
        bool isFree = false)
    {
        var onSale = api.PutOnSale(seats, startsIn, tenant, isFree);
        await api.HandledAsync(onSale, tenant);
        return new PerformanceId(onSale.PerformanceId.Value);
    }

    public static PerformancePutOnSaleIntegrationEvent PutOnSale(
        this ReservationsApi api,
        int seats = 8,
        TimeSpan? startsIn = null,
        string tenant = ReservationsApi.Acme,
        bool isFree = false)
    {
        PerformancePrice[] prices = isFree ? [.. Prices.Select(price => price with { PriceInCents = 0 })] : Prices;
        var startsAt = api.Time.GetUtcNow() + (startsIn ?? TimeSpan.FromDays(7));
        var performance = api.Script(PerformanceState.OnSale, tenant, prices);
        return new PerformancePutOnSaleIntegrationEvent(
            performance.PerformanceId,
            new HallId(Guid.CreateVersion7()),
            performance.Title,
            startsAt,
            startsAt.AddHours(2),
            [.. Enumerable.Range(1, seats).Select(seat => new PerformanceSeat("Stalls", "S", $"S{seat}"))],
            prices);
    }

    public static PerformanceId Draft(this ReservationsApi api, string tenant = ReservationsApi.Acme) =>
        new(api.Script(PerformanceState.Draft, tenant, Prices).PerformanceId.Value);

    public static async Task CancelPerformanceAsync(
        this ReservationsApi api,
        PerformanceId performanceId,
        bool isOnSale = true)
    {
        var cancelled = api.Catalog.Change(new CatalogPerformanceId(performanceId.Value), PerformanceState.Cancelled);
        await api.HandledAsync(
            new PerformanceCancelledIntegrationEvent(
                cancelled.PerformanceId,
                new HallId(Guid.CreateVersion7()),
                api.Time.GetUtcNow(),
                isOnSale),
            cancelled.Tenant);
    }

    public static async Task CompletePerformanceAsync(this ReservationsApi api, PerformanceId performanceId)
    {
        var completed = api.Catalog.Change(new CatalogPerformanceId(performanceId.Value), PerformanceState.Completed);
        await api.HandledAsync(
            new PerformanceCompletedIntegrationEvent(
                completed.PerformanceId,
                new HallId(Guid.CreateVersion7()),
                api.Time.GetUtcNow()),
            completed.Tenant);
    }

    private static ScriptedPerformance Script(
        this ReservationsApi api,
        PerformanceState state,
        string tenant,
        IReadOnlyList<PerformancePrice> prices)
    {
        var performance = new ScriptedPerformance(
            new CatalogPerformanceId(Guid.CreateVersion7()),
            tenant,
            "Swan Lake",
            state,
            prices);
        api.Catalog.Add(performance);
        return performance;
    }

    private static async Task HandledAsync<TEvent>(this ReservationsApi api, TEvent integrationEvent, string tenant)
        where TEvent : class, IIntegrationEvent<TEvent>
    {
        var delivered = Assert.Single(await api.Host.DeliverAsync(integrationEvent, tenant, Cancellation));
        Assert.Equal(DeliveryStatus.Handled, delivered.Status);
    }
}
