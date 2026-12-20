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
    public Task<Payment?> GetAsync(PaymentId paymentId, CancellationToken cancellationToken) =>
        db.Payments.SingleOrDefaultAsync(p => p.Id == paymentId, cancellationToken);

    /// <inheritdoc />
    public Task<Payment?> FindByOrderAsync(OrderId orderId, CancellationToken cancellationToken) =>
        db.Payments.SingleOrDefaultAsync(p => p.OrderId == orderId, cancellationToken);

    /// <inheritdoc />
    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Payment payment, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payment);
        await dispatcher.DispatchAsync(payment.DequeueEvents(), outbox, cancellationToken);
        return await db.SaveAggregateAsync(payment, cancellationToken);
    }
}
