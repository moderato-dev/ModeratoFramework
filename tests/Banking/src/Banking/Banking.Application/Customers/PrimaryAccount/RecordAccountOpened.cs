using Banking.Application.Accounts.PayWelcomeBonus;
using Banking.Application.Contracts.Accounts;
using Banking.Domain.Customers;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Customers;
using Moderato.Jobs.Abstractions;
using Moderato.Messaging.Abstractions;

namespace Banking.Application.Customers.PrimaryAccount;

// <snippet:record-account-opened>
/// <summary>
/// Subscriber of <c>banking.account-opened.v1</c> (inbox: once per message). Records the customer's primary account and, for
/// the first account, schedules the welcome bonus a week later. Scheduling comes first and deduplicates on the account, so a
/// retry after a failed save does not schedule twice; scheduling from the use case itself would not be transactional (ADR-0021).
/// </summary>
public sealed class RecordAccountOpened(ICustomerRepository customers, IJobScheduler jobs, TimeProvider time)
    : IIntegrationEventHandler<AccountOpenedIntegrationEvent>
{
    /// <inheritdoc />
    public async Task<MessageOutcome> HandleAsync(
        AccountOpenedIntegrationEvent integrationEvent, MessageContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var customer = await customers.GetAsync(integrationEvent.CustomerId, cancellationToken);
        if (customer is null)
            return MessageOutcome.From(new CustomerNotFoundError(integrationEvent.CustomerId));   // NotFoundError: rejected (dead letter)

        if (integrationEvent.IsFirstAccount)
        {
            var runAt = time.GetUtcNow().AddDays(AccountConstants.WelcomeBonusDelayInDays);
            // <snippet:schedule-welcome-bonus>
            await jobs.ScheduleAsync(
                new PayWelcomeBonusArgs(integrationEvent.AccountId), runAt,
                JobOptions.Deduplicate(integrationEvent.AccountId.ToString()), cancellationToken);
            // </snippet:schedule-welcome-bonus>
        }

        customer.RecordAccountOpened(new(integrationEvent.AccountId, integrationEvent.OpenedAt));
        var saved = await customers.SaveAsync(customer, cancellationToken);
        return saved.Match(() => MessageOutcome.Handled, MessageOutcome.From);   // ConcurrencyError: retried (reload, run again)
    }
}
// </snippet:record-account-opened>
