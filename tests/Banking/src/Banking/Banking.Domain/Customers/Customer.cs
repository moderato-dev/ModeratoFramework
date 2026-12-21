using Banking.Domain.Shared.Customers;
using Moderato.Domain;

namespace Banking.Domain.Customers;

/// <summary>
/// A customer of the bank. Opening an account reads it (a blocked customer cannot open one); the first account opened
/// becomes its primary account through the <c>AccountOpened</c> integration event, not in the same transaction.
/// </summary>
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

    /// <summary>The ID; <c>default</c> until the customer is stored (identity).</summary>
    public CustomerId Id { get; private set; }

    /// <summary>The name.</summary>
    public CustomerName Name { get; private set; }

    /// <summary>
    /// The identity provider's user ID of the customer's own online banking login, if any: the holder of its accounts.
    /// </summary>
    public string? OnlineBankingUserId { get; private set; }

    /// <summary>Whether the bank blocked the customer: no new accounts.</summary>
    public bool IsBlocked { get; private set; }

    /// <summary>The first account the customer opened, once recorded.</summary>
    public AccountReference? PrimaryAccount { get; private set; }

    /// <summary>Registers a new customer.</summary>
    /// <param name="name">The checked name.</param>
    /// <param name="onlineBankingUserId">The customer's own login, if any.</param>
    /// <returns>The new customer, not stored yet.</returns>
    public static Customer Register(CustomerName name, string? onlineBankingUserId) =>
        new(default, name, onlineBankingUserId, isBlocked: false, primaryAccount: null, version: 0);

    /// <summary>
    /// Rebuilds a stored customer: tests build on it (EF Core loads through the private constructor).
    /// </summary>
    /// <param name="id">The ID.</param>
    /// <param name="name">The name.</param>
    /// <param name="onlineBankingUserId">The customer's own login, if any.</param>
    /// <param name="isBlocked">Whether the customer is blocked.</param>
    /// <param name="primaryAccount">The primary account, if recorded.</param>
    /// <param name="version">The stored version.</param>
    /// <returns>The customer.</returns>
    public static Customer FromStorage(
        CustomerId id,
        CustomerName name,
        string? onlineBankingUserId,
        bool isBlocked,
        AccountReference? primaryAccount,
        long version) =>
        new(id, name, onlineBankingUserId, isBlocked, primaryAccount, version);

    /// <summary>Blocks the customer; blocking a blocked customer changes nothing.</summary>
    public void Block() => IsBlocked = true;

    /// <summary>
    /// Records the first account the customer opened. Events can arrive late or twice: an account opened earlier than
    /// the recorded one replaces it, the same or a later one changes nothing.
    /// </summary>
    /// <param name="account">The opened account.</param>
    public void RecordAccountOpened(AccountReference account)
    {
        if (PrimaryAccount is null || account.OpenedAt < PrimaryAccount.OpenedAt)
            PrimaryAccount = account;
    }
}
