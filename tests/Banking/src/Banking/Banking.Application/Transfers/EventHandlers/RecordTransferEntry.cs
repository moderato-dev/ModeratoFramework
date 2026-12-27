using Banking.Application.Contracts.Transfers.Events;
using Banking.Domain.Shared.Transfers.Errors;
using Banking.Domain.Transfers;
using Moderato.Messaging.Abstractions;

namespace Banking.Application.Transfers.EventHandlers;

public sealed class RecordTransferEntry(
    ITransferRepository transfers
) : IIntegrationEventHandler<TransferEntryAnsweredIntegrationEvent>
{
    public async Task<MessageOutcome> HandleAsync(
        TransferEntryAnsweredIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var transfer = await transfers.GetAsync(integrationEvent.TransferId, cancellationToken);
        if (transfer is null)
            return MessageOutcome.From(new TransferErrors.NotFound(integrationEvent.TransferId));

        transfer.RecordEntry(integrationEvent.Entry, integrationEvent.IsBooked);
        var saved = await transfers.SaveAsync(transfer, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From
        );
    }
}
