using Banking.Application.Contracts.Transfers.Events;
using Banking.Domain.Transfers.Events;
using Moderato.Messaging.Abstractions;

namespace Banking.Application.Transfers.EventHandlers;

public sealed class PublishTransferStarted : IDomainEventHandler<TransferStarted>
{
    public ValueTask HandleAsync(TransferStarted domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        outbox.Publish(
            new TransferStartedIntegrationEvent(domainEvent.TransferId, domainEvent.DueAt),
            domainEvent.TransferId.ToString());
        return ValueTask.CompletedTask;
    }
}
