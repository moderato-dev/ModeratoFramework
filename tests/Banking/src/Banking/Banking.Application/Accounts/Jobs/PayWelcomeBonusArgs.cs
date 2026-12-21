using Banking.Domain.Shared.Accounts;

namespace Banking.Application.Accounts.Jobs;

// <snippet:pay-welcome-bonus-args>
// args: IDs only, stored as JSON while pending: add properties, never rename.
public sealed record PayWelcomeBonusArgs(AccountId AccountId);
// </snippet:pay-welcome-bonus-args>
