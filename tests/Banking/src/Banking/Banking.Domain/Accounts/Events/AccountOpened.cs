using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Customers;
using Moderato.Domain;

namespace Banking.Domain.Accounts.Events;

// <snippet:account-opened>
// domain event: stays in the module.
public sealed record AccountOpened(
    AccountId AccountId,
    CustomerId CustomerId,
    AccountName Name,
    DateTimeOffset OpenedAt,
    bool IsFirstAccount
) : IDomainEvent;
// </snippet:account-opened>
