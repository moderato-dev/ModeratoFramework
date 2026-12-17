using Payments.Domain.Payments;
using Payments.Domain.Shared;
using Payments.Domain.Shared.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Messaging.Abstractions;
using Moderato.Results;

namespace Payments.Infrastructure.Database.Payments;

/// <summary>Payments in <c>payments.Payments</c>, whole aggregates, version-guarded; one payment per order (unique per tenant).</summary>
/// <param name="db">The module's DbContext.</param>
/// <param name="outbox">The module's outbox.</param>
/// <param name="dispatcher">Domain events → integration events.</param>
public sealed class PaymentRepository(
    PaymentsDbContext db, [FromKeyedServices(PaymentsNames.Module)] IOutbox outbox, IDomainEventDispatcher dispatcher) : IPaymentRepository
{
    /// <inheritdoc />
    public async Task<Payment?> GetAsync(PaymentId paymentId, CancellationToken cancellationToken)
    {
        var row = await db.Payments.AsNoTracking().SingleOrDefaultAsync(p => p.Id == paymentId, cancellationToken);
        return row?.ToDomain();
    }

    /// <inheritdoc />
    public async Task<Payment?> FindByOrderAsync(OrderId orderId, CancellationToken cancellationToken)
    {
        var row = await db.Payments.AsNoTracking().SingleOrDefaultAsync(p => p.OrderId == orderId, cancellationToken);
        return row?.ToDomain();
    }

    /// <inheritdoc />
    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Payment payment, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payment);
        var row = await db.Payments.SingleOrDefaultAsync(p => p.Id == payment.Id, cancellationToken);
        if (row is null)
        {
            if (payment.Version != 0) return new ConcurrencyConflictError();
            row = new PaymentRow { Id = payment.Id };
            db.Payments.Add(row);
        }

        row.ApplyFrom(payment);
        await dispatcher.DispatchAsync(payment.DequeueEvents(), outbox, cancellationToken);
        return await db.SaveAggregateAsync(row, payment, cancellationToken);
    }
}
