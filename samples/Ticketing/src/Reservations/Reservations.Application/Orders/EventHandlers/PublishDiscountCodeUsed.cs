using Moderato.Messaging.Abstractions;
using Reservations.Application.Contracts.DiscountCodes.Events;
using Reservations.Domain.Orders.Events;

namespace Reservations.Application.Orders.EventHandlers;

public sealed class PublishDiscountCodeUsed : IDomainEventHandler<DiscountCodeUsed>
{
    public ValueTask HandleAsync(DiscountCodeUsed domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        outbox.Publish(
            new DiscountCodeUsedIntegrationEvent(domainEvent.DiscountCodeId, domainEvent.OrderId),
            domainEvent.DiscountCodeId.ToString());
        return ValueTask.CompletedTask;
    }
}
