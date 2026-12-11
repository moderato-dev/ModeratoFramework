using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Customers;

namespace Banking.Infrastructure.Database.Accounts;

/// <summary>Storage model of an account (<c>banking.Accounts</c>); the tenant and audit columns are shadow properties.</summary>
internal sealed class AccountRow
{
    public AccountId Id { get; set; }

    public CustomerId CustomerId { get; set; }

    public string Name { get; set; } = string.Empty;

    public decimal Balance { get; set; }

    public decimal WithdrawalLimit { get; set; }

    public DateTimeOffset OpenedAt { get; set; }

    public bool IsClosed { get; set; }

    public bool IsWelcomeBonusPaid { get; set; }

    public long Version { get; set; }

    public Account ToDomain() => Account.FromStorage(
        Id, CustomerId, AccountName.FromStorage(Name), Balance, Domain.Accounts.WithdrawalLimit.FromStorage(WithdrawalLimit),
        OpenedAt, IsClosed, IsWelcomeBonusPaid, Version);

    public void ApplyFrom(Account account)
    {
        CustomerId = account.CustomerId;
        Name = account.Name.Value;
        Balance = account.Balance;
        WithdrawalLimit = account.WithdrawalLimit.Value;
        OpenedAt = account.OpenedAt;
        IsClosed = account.IsClosed;
        IsWelcomeBonusPaid = account.IsWelcomeBonusPaid;
    }
}
