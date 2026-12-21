using Moderato.Messaging.Abstractions;
using Reservations.Application.Contracts.DiscountCodes;
using Reservations.Domain.Orders.Events;

namespace Reservations.Application.Orders.EventHandlers;

/// <summary>Domain event → <see cref="DiscountCodeUsedIntegrationEvent"/> in the outbox (partition: the discount code).</summary>
public sealed class PublishDiscountCodeUsed : IDomainEventHandler<DiscountCodeUsed>
{
    /// <inheritdoc />
    public ValueTask HandleAsync(DiscountCodeUsed domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(outbox);
        outbox.Publish(new DiscountCodeUsedIntegrationEvent(domainEvent.DiscountCodeId, domainEvent.OrderId), domainEvent.DiscountCodeId.ToString());
        return ValueTask.CompletedTask;
    }
}
