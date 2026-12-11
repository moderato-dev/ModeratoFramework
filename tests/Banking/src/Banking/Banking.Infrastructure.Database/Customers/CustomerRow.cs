using Banking.Domain.Customers;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Customers;

namespace Banking.Infrastructure.Database.Customers;

/// <summary>Storage model of a customer (<c>banking.Customers</c>); the tenant and audit columns are shadow properties.</summary>
internal sealed class CustomerRow
{
    public CustomerId Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? OnlineBankingUserId { get; set; }

    public bool IsBlocked { get; set; }

    public AccountId? PrimaryAccountId { get; set; }

    public DateTimeOffset? PrimaryAccountOpenedAt { get; set; }

    public long Version { get; set; }

    public Customer ToDomain() => Customer.FromStorage(
        Id, CustomerName.FromStorage(Name), OnlineBankingUserId, IsBlocked,
        PrimaryAccountId is { } accountId && PrimaryAccountOpenedAt is { } openedAt ? new AccountReference(accountId, openedAt) : null,
        Version);

    public void ApplyFrom(Customer customer)
    {
        Name = customer.Name.Value;
        OnlineBankingUserId = customer.OnlineBankingUserId;
        IsBlocked = customer.IsBlocked;
        PrimaryAccountId = customer.PrimaryAccount?.AccountId;
        PrimaryAccountOpenedAt = customer.PrimaryAccount?.OpenedAt;
    }
}
