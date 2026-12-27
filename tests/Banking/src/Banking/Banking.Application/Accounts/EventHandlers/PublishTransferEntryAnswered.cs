using Banking.Application.Contracts.Transfers.Events;
using Banking.Domain.Accounts.Events;
using Moderato.Messaging.Abstractions;

namespace Banking.Application.Accounts.EventHandlers;

public sealed class PublishTransferEntryAnswered : IDomainEventHandler<TransferEntryAnswered>
{
    public ValueTask HandleAsync(
        TransferEntryAnswered domainEvent,
        IOutbox outbox,
        CancellationToken cancellationToken)
    {
        outbox.Publish(
            new TransferEntryAnsweredIntegrationEvent(
                domainEvent.TransferId,
                domainEvent.Entry,
                domainEvent.IsBooked),
            domainEvent.TransferId.ToString());
        return ValueTask.CompletedTask;
    }
}
