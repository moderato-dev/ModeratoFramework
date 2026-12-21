using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Customers;
using Moderato.Domain;

namespace Banking.Domain.Accounts.Events;

// <snippet:account-opened>
// domain event: stays in the module.
/// <summary>An account was opened. Published as <c>AccountOpenedIntegrationEvent</c> through the outbox.</summary>
/// <param name="AccountId">The new account.</param>
/// <param name="CustomerId">Its holder.</param>
/// <param name="Name">Its name.</param>
/// <param name="OpenedAt">When it was opened.</param>
/// <param name="IsFirstAccount">Whether the customer had no open account before: it earns the welcome bonus.</param>
public sealed record AccountOpened(
    AccountId AccountId, CustomerId CustomerId, AccountName Name, DateTimeOffset OpenedAt, bool IsFirstAccount)
    : IDomainEvent;
// </snippet:account-opened>
