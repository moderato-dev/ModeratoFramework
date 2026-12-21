using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Messaging.Abstractions;
using Moderato.Results;
using Payments.Domain.Payments;
using Payments.Domain.Shared;
using Payments.Domain.Shared.Payments;

namespace Payments.Infrastructure.Database.Payments;

public sealed class PaymentRepository(
    PaymentsDbContext db,
    [FromKeyedServices(PaymentsNames.Module)] IOutbox outbox,
    IDomainEventDispatcher dispatcher
) : IPaymentRepository
{
    public Task<Payment?> GetAsync(PaymentId paymentId, CancellationToken cancellationToken) =>
        db.Payments.SingleOrDefaultAsync(p => p.Id == paymentId, cancellationToken);

    public Task<Payment?> FindByOrderAsync(OrderId orderId, CancellationToken cancellationToken) =>
        db.Payments.SingleOrDefaultAsync(p => p.OrderId == orderId, cancellationToken);

    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Payment payment, CancellationToken cancellationToken)
    {
        await dispatcher.DispatchAsync(payment.DequeueEvents(), outbox, cancellationToken);
        return await db.SaveAggregateAsync(payment, cancellationToken);
    }
}
