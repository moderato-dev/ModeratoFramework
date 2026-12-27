using Moderato.Messaging.Abstractions;
using Payments.Application.Contracts.Payments.Events;
using Payments.Domain.Payments.Events;

namespace Payments.Application.Payments.EventHandlers;

public sealed class PublishPaymentSucceeded : IDomainEventHandler<PaymentSucceeded>
{
    public ValueTask HandleAsync(PaymentSucceeded domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        outbox.Publish(
            new PaymentSucceededIntegrationEvent(
                domainEvent.OrderId,
                domainEvent.PaymentId,
                domainEvent.AmountInCents,
                domainEvent.Currency,
                domainEvent.SucceededAt),
            domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
