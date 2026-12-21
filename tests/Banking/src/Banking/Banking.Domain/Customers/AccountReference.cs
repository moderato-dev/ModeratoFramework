using Banking.Domain.Shared.Accounts;

namespace Banking.Domain.Customers;

public sealed record AccountReference(AccountId AccountId, DateTimeOffset OpenedAt);
