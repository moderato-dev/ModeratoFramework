using Banking.Application.Contracts.Accounts;
using Banking.Domain.Customers;
using Banking.Domain.Shared.Customers.Errors;
using Moderato.Messaging.Abstractions;

namespace Banking.Application.Customers.EventHandlers;

// <snippet:record-account-opened>
/// <summary>
/// Subscriber of <c>banking.account-opened.v1</c> (inbox: once per message). Records the customer's primary account: a
/// second aggregate, so its own transaction after the one that opened the account.
/// </summary>
public sealed class RecordAccountOpened(
    ICustomerRepository customers
) : IIntegrationEventHandler<AccountOpenedIntegrationEvent>
{
    /// <inheritdoc />
    public async Task<MessageOutcome> HandleAsync(
        AccountOpenedIntegrationEvent integrationEvent, MessageContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var customer = await customers.GetAsync(integrationEvent.CustomerId, cancellationToken);
        if (customer is null)
            // NotFoundError: rejected (dead letter)
            return MessageOutcome.From(new CustomerErrors.NotFound(integrationEvent.CustomerId));

        customer.RecordAccountOpened(new(integrationEvent.AccountId, integrationEvent.OpenedAt));
        var saved = await customers.SaveAsync(customer, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From   // ConcurrencyError: retried (reload, run again)
        );
    }
}
// </snippet:record-account-opened>
