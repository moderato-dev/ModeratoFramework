using Banking.Domain.Shared.Accounts;

namespace Banking.Application.Accounts.PayWelcomeBonus;

/// <summary>Arguments of <see cref="PayWelcomeBonusJob"/>: IDs only (stored as JSON while pending: add properties, never rename).</summary>
/// <param name="AccountId">The customer's first account.</param>
public sealed record PayWelcomeBonusArgs(AccountId AccountId);
