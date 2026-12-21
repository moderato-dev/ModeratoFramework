using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Results;

namespace Banking.Domain.Accounts;

/// <summary>
/// The most a holder can withdraw at once: from one cent up to <see cref="AccountConstants.MaxWithdrawalLimit"/>.
/// </summary>
public readonly record struct WithdrawalLimit
{
    private WithdrawalLimit(decimal value) => Value = value;

    /// <summary>The limit of a new account.</summary>
    public static WithdrawalLimit Default { get; } = new(AccountConstants.DefaultWithdrawalLimit);

    /// <summary>The limit in euro.</summary>
    public decimal Value { get; }

    /// <summary>Checks <paramref name="value"/>.</summary>
    /// <param name="value">The input, in euro.</param>
    /// <returns>The limit, or why it is not valid.</returns>
    public static Result<WithdrawalLimit, AccountErrors.InvalidWithdrawalLimit> Create(decimal value) =>
        value is >= 0.01m and <= AccountConstants.MaxWithdrawalLimit && decimal.Round(value, 2) == value
            ? new WithdrawalLimit(value)
            : new AccountErrors.InvalidWithdrawalLimit(AccountConstants.MaxWithdrawalLimit);

    /// <summary>Rebuilds a stored limit; storage only, no checks.</summary>
    /// <param name="value">The stored value.</param>
    /// <returns>The limit.</returns>
    public static WithdrawalLimit FromStorage(decimal value) => new(value);
}
