using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Customers;
using Moderato.Contracts;

namespace Banking.Application.Contracts.Accounts.Events;

// <snippet:account-opened-integration-event>
/// <summary>
/// An account was opened. Consumers: Banking itself (primary account, welcome bonus).
/// The envelope carries tenant, trace context and audit scope; the body only IDs and facts.
/// </summary>
/// <param name="AccountId">The new account.</param>
/// <param name="CustomerId">Its holder.</param>
/// <param name="OpenedAt">When it was opened.</param>
/// <param name="IsFirstAccount">Whether it is the customer's first open account.</param>
public sealed record AccountOpenedIntegrationEvent(
    AccountId AccountId,
    CustomerId CustomerId,
    DateTimeOffset OpenedAt,
    bool IsFirstAccount
) : IIntegrationEvent<AccountOpenedIntegrationEvent>
{
    /// <summary>
    /// The wire name: <c>&lt;module&gt;.&lt;kebab-name&gt;.v&lt;n&gt;</c>; a breaking body change is a new type with
    /// <c>.v2</c>.
    /// </summary>
    public static string MessageType => "banking.account-opened.v1";
}
// </snippet:account-opened-integration-event>
