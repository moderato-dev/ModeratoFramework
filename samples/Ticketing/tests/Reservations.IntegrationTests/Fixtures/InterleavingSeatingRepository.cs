using Microsoft.Extensions.DependencyInjection;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Results;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using Reservations.Infrastructure.Database.Seatings;

namespace Reservations.IntegrationTests.Fixtures;

/// <summary>
/// The real repository, except that a save registered in <see cref="ConcurrentHolds"/> first lets "another buyer" hold
/// the seat in another scope and save it: two buyers, one seat, deterministic (no timing, no parallel requests).
/// </summary>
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
        ArgumentNullException.ThrowIfNull(seating);
        if (holds.Take(seating.Id) is { } seat)
            await HoldForAnotherBuyerAsync(seating.Id, seat, cancellationToken);
        return await inner.SaveAsync(seating, cancellationToken);
    }

    public Task<IReadOnlyList<PerformanceId>> ListSellingAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        inner.ListSellingAsync(now, cancellationToken);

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
            time);
        Assert.True(held.IsSuccess, held.ToString());
        var saved = await repository.SaveAsync(other, cancellationToken);
        Assert.True(saved.IsSuccess, saved.ToString());
    }
}
