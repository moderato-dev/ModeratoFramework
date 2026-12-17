using Banking.Application.Contracts.Accounts;
using Banking.Domain.Accounts;

namespace Banking.Application.Accounts;

/// <summary>Domain to contract.</summary>
internal static class AccountMapping
{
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
