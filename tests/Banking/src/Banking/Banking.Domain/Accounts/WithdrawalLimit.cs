using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Results;

namespace Banking.Domain.Accounts;

public readonly record struct WithdrawalLimit
{
    private WithdrawalLimit(decimal value) => Value = value;
    public static WithdrawalLimit Default { get; } = new(AccountConstants.DefaultWithdrawalLimit);

    public decimal Value { get; }

    public static Result<WithdrawalLimit, AccountErrors.InvalidWithdrawalLimit> Create(decimal value) =>
        value is >= 0.01m and <= AccountConstants.MaxWithdrawalLimit && decimal.Round(value, 2) == value
            ? new WithdrawalLimit(value)
            : new AccountErrors.InvalidWithdrawalLimit(AccountConstants.MaxWithdrawalLimit);

    public static WithdrawalLimit FromStorage(decimal value) => new(value);
}
