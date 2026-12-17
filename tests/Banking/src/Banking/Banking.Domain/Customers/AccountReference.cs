using Banking.Domain.Shared.Accounts;

namespace Banking.Domain.Customers;

/// <summary>Another aggregate's account, as a customer knows it: by ID and when it was opened.</summary>
/// <param name="AccountId">The account.</param>
/// <param name="OpenedAt">When it was opened.</param>
public sealed record AccountReference(AccountId AccountId, DateTimeOffset OpenedAt);
