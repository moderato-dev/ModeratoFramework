using Microsoft.Extensions.DependencyInjection;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Results;
using Reservations.Domain.Orders;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using Reservations.Infrastructure.Database.Seatings;

namespace Reservations.IntegrationTests.Fixtures;

public sealed class InterleavingSeatingRepository(
    SeatingRepository inner,
    ConcurrentHolds holds,
    IServiceScopeFactory scopes,
    ITenantContext tenant,
    TimeProvider time
) : ISeatingRepository
{
    public Task<Seating?> GetAsync(PerformanceId performanceId, CancellationToken cancellationToken) =>
        inner.GetAsync(performanceId, cancellationToken);

    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Seating seating, CancellationToken cancellationToken)
    {
        await HoldPendingSeatAsync(seating, cancellationToken);
        return await inner.SaveAsync(seating, cancellationToken);
    }

    public async Task<Result<ConcurrencyConflictError>> SaveWithOrderAsync(
        Seating seating,
        Order placed,
        CancellationToken cancellationToken)
    {
        await HoldPendingSeatAsync(seating, cancellationToken);
        return await inner.SaveWithOrderAsync(seating, placed, cancellationToken);
    }

    public Task<IReadOnlyList<PerformanceId>> ListSellingAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        inner.ListSellingAsync(now, cancellationToken);

    private async Task HoldPendingSeatAsync(Seating seating, CancellationToken cancellationToken)
    {
        if (holds.Take(seating.Id) is { } seat)
            await HoldForAnotherBuyerAsync(seating.Id, seat, cancellationToken);
    }

    private async Task HoldForAnotherBuyerAsync(
        PerformanceId performanceId,
        string seat,
        CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(
            tenant.TenantId ?? throw new InvalidOperationException("No tenant."));
        var repository = scope.ServiceProvider.GetRequiredService<SeatingRepository>();
        var other = await repository.GetAsync(performanceId, cancellationToken) ?? throw new InvalidOperationException(
            "Gone.");
        var zone = other.Seats.Single(s => s.Label == seat).Zone;
        var held = other.Hold(
            OrderId.New(time),
            [new SeatRequest(seat, TicketType.Adult)],
            BasePrices.From([new BasePrice(zone, TicketType.Adult, 1000)]),
            SeatingConstants.MaxSeatsPerOrder,
            time);
        Assert.True(held.IsSuccess, held.ToString());
        var saved = await repository.SaveAsync(other, cancellationToken);
        Assert.True(saved.IsSuccess, saved.ToString());
    }
}
