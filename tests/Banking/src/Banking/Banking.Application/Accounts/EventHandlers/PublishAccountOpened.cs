using Banking.Application.Contracts.Accounts;
using Banking.Domain.Accounts.Events;
using Banking.Domain.Shared.Accounts;
using Moderato.Messaging.Abstractions;

namespace Banking.Application.Accounts.EventHandlers;

// <snippet:publish-account-opened>
// in the aggregate's EventHandlers/; it only translates.
/// <summary>
/// Domain event to integration event, inside the transaction that opened the account (the repository dispatches it).
/// </summary>
public sealed class PublishAccountOpened : IDomainEventHandler<AccountOpened>
{
    /// <inheritdoc />
    public ValueTask HandleAsync(AccountOpened domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        outbox.Publish(
            new AccountOpenedIntegrationEvent(
                domainEvent.AccountId,
                domainEvent.CustomerId,
                domainEvent.OpenedAt,
                domainEvent.IsFirstAccount),
            domainEvent.CustomerId.ToString());   // partition: one customer's events in order
        if (domainEvent.IsFirstAccount)
        {
            outbox.Publish(
                new WelcomeBonusDueIntegrationEvent(
                    domainEvent.AccountId,
                    domainEvent.OpenedAt.AddDays(AccountConstants.WelcomeBonusDelayInDays)),
                domainEvent.CustomerId.ToString());
        }

        return ValueTask.CompletedTask;
    }
}
// </snippet:publish-account-opened>
