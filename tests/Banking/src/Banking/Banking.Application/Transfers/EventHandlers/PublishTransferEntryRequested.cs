using Banking.Application.Contracts.Transfers.Events;
using Banking.Domain.Transfers.Events;
using Moderato.Messaging.Abstractions;

namespace Banking.Application.Transfers.EventHandlers;

public sealed class PublishTransferEntryRequested : IDomainEventHandler<TransferEntryRequested>
{
    public ValueTask HandleAsync(
        TransferEntryRequested domainEvent,
        IOutbox outbox,
        CancellationToken cancellationToken)
    {
        outbox.Publish(
            new TransferEntryRequestedIntegrationEvent(
                domainEvent.TransferId,
                domainEvent.AccountId,
                domainEvent.Entry,
                domainEvent.Amount.Value),
            domainEvent.TransferId.ToString());
        return ValueTask.CompletedTask;
    }
}
