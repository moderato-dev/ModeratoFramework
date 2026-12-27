using Banking.Domain.Shared.Accounts;
using Moderato.Contracts;

namespace Banking.Application.Contracts.Accounts.Events;

/// <summary>
/// A customer's first account earns the welcome bonus at <paramref name="DueAt"/>. Consumer: Banking itself (a
/// timeout).
/// </summary>
/// <param name="AccountId">The customer's first account.</param>
/// <param name="DueAt">When the bonus is paid.</param>
public sealed record WelcomeBonusDueIntegrationEvent(AccountId AccountId, DateTimeOffset DueAt)
    : IIntegrationEvent<WelcomeBonusDueIntegrationEvent>
{
    /// <summary>The wire name.</summary>
    public static string MessageType => "banking.welcome-bonus-due.v1";
}
