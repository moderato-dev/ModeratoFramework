using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Customers;
using Moderato.Contracts;

namespace Banking.Application.Contracts.Accounts;

// <snippet:account-opened-integration-event>
/// <summary>
/// <c>banking.account-opened.v1</c>: an account was opened. Consumers: Banking itself (primary account, welcome bonus).
/// The envelope carries tenant, trace context and audit scope; the body only IDs and facts.
/// </summary>
/// <param name="AccountId">The new account.</param>
/// <param name="CustomerId">Its holder.</param>
/// <param name="OpenedAt">When it was opened.</param>
/// <param name="IsFirstAccount">Whether it is the customer's first open account.</param>
public sealed record AccountOpenedIntegrationEvent(AccountId AccountId, CustomerId CustomerId, DateTimeOffset OpenedAt, bool IsFirstAccount)
    : IIntegrationEvent;
// </snippet:account-opened-integration-event>
