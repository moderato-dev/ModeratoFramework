using Banking.Domain.Shared.Customers;
using Moderato.Domain;

namespace Banking.Domain.Customers;

public sealed class Customer : AggregateRoot
{
    private Customer()
    {
    }

    private Customer(
        CustomerId id,
        CustomerName name,
        string? onlineBankingUserId,
        bool isBlocked,
        AccountReference? primaryAccount,
        long version)
        : base(version)
    {
        Id = id;
        Name = name;
        OnlineBankingUserId = onlineBankingUserId;
        IsBlocked = isBlocked;
        PrimaryAccount = primaryAccount;
    }

    public CustomerId Id { get; private set; }

    public CustomerName Name { get; private set; }

    public string? OnlineBankingUserId { get; private set; }

    public bool IsBlocked { get; private set; }

    public AccountReference? PrimaryAccount { get; private set; }

    public static Customer Register(CustomerName name, string? onlineBankingUserId) =>
        new(default, name, onlineBankingUserId, isBlocked: false, primaryAccount: null, version: 0);

    public static Customer FromStorage(
        CustomerId id,
        CustomerName name,
        string? onlineBankingUserId,
        bool isBlocked,
        AccountReference? primaryAccount,
        long version) =>
        new(id, name, onlineBankingUserId, isBlocked, primaryAccount, version);

    public void Block() => IsBlocked = true;

    public void RecordAccountOpened(AccountReference account)
    {
        if (PrimaryAccount is null || account.OpenedAt < PrimaryAccount.OpenedAt)
            PrimaryAccount = account;
    }
}
