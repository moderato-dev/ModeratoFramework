using Banking.Domain.Shared.Accounts;

namespace Banking.Application.Accounts.Jobs;

// <snippet:pay-welcome-bonus-args>
// args: IDs only, stored as JSON while pending: add properties, never rename.
/// <summary>
/// Arguments of <see cref="PayWelcomeBonusJob"/>: IDs only (stored as JSON while pending: add properties, never
/// rename).
/// </summary>
/// <param name="AccountId">The customer's first account.</param>
public sealed record PayWelcomeBonusArgs(AccountId AccountId);
// </snippet:pay-welcome-bonus-args>
