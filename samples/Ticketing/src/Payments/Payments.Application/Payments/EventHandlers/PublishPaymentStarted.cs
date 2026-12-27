using Moderato.Messaging.Abstractions;
using Payments.Application.Contracts.Payments.Events;
using Payments.Domain.Payments.Events;

namespace Payments.Application.Payments.EventHandlers;

public sealed class PublishPaymentStarted : IDomainEventHandler<PaymentStarted>
{
    public ValueTask HandleAsync(PaymentStarted domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        outbox.Publish(
            new PaymentStartedIntegrationEvent(domainEvent.PaymentId, domainEvent.OrderId),
            domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
