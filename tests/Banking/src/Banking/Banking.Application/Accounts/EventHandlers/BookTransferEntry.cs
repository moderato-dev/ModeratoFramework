using Banking.Application.Contracts.Transfers.Events;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Messaging.Abstractions;

namespace Banking.Application.Accounts.EventHandlers;

public sealed class BookTransferEntry(
    IAccountRepository accounts
) : IIntegrationEventHandler<TransferEntryRequestedIntegrationEvent>
{
    public async Task<MessageOutcome> HandleAsync(
        TransferEntryRequestedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        // <snippet:invalid-value-in-a-message>
        // an event handler: no endpoint checked this value; an invalid one is dead-lettered with its reason
        var amount = Amount.Create(integrationEvent.Amount);
        if (amount.IsFailure)
            return MessageOutcome.From(amount.Error);

        // </snippet:invalid-value-in-a-message>

        var account = await accounts.GetAsync(integrationEvent.AccountId, cancellationToken);
        if (account is null)
            return MessageOutcome.From(new AccountErrors.NotFound(integrationEvent.AccountId));

        account.BookTransferEntry(integrationEvent.TransferId, integrationEvent.Entry, amount.Value);
        var saved = await accounts.SaveAsync(account, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From
        );
    }
}
