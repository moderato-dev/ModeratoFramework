using System.Linq.Expressions;
using Banking.Application.Contracts.Accounts.Responses;
using Banking.Domain.Accounts;

namespace Banking.Application.Accounts;

// <snippet:account-mappings>
// one file per aggregate: ToResponse() and the ToListItem projection the read store pages with.
public static class AccountMappings
{
    public static readonly Expression<Func<Account, AccountListItem>> ToListItem = account => new AccountListItem
    {
        AccountId = account.Id,
        Name = account.Name.Value,
        Balance = account.Balance,
        IsClosed = account.IsClosed,
    };

    public static AccountResponse ToResponse(this Account account) => new()
    {
        AccountId = account.Id,
        CustomerId = account.CustomerId,
        Name = account.Name.Value,
        Balance = account.Balance,
        WithdrawalLimit = account.WithdrawalLimit.Value,
        IsClosed = account.IsClosed,
        OpenedAt = account.OpenedAt,
        Version = account.Version,
    };

    public static BalanceResponse ToBalance(this Account account) =>
        new() { AccountId = account.Id, Balance = account.Balance, Version = account.Version };
}
// </snippet:account-mappings>
