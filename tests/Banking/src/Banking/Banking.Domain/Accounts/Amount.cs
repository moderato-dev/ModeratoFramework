using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Results;

namespace Banking.Domain.Accounts;

/// <summary>
/// An amount of money in euro to deposit or withdraw: positive, whole cents, at most
/// <see cref="AccountConstants.MaxAmount"/>.
/// </summary>
public readonly record struct Amount
{
    private Amount(decimal value) => Value = value;

    /// <summary>The amount in euro.</summary>
    public decimal Value { get; }

    /// <summary>Checks <paramref name="value"/> at the edge.</summary>
    /// <param name="value">The input, in euro.</param>
    /// <returns>The amount, or why it is not valid.</returns>
    public static Result<Amount, AccountErrors.InvalidAmount> Create(decimal value)
    {
        if (value <= 0)
            return new AccountErrors.InvalidAmount(AmountProblem.NotPositive);

        if (value > (decimal)AccountConstants.MaxAmount)
            return new AccountErrors.InvalidAmount(AmountProblem.TooLarge);

        if (decimal.Round(value, 2) != value)
            return new AccountErrors.InvalidAmount(AmountProblem.TooManyDecimals);

        return new Amount(value);
    }

    /// <summary>An amount the bank itself decides (the welcome bonus); no checks.</summary>
    /// <param name="value">The amount in euro.</param>
    /// <returns>The amount.</returns>
    internal static Amount Trusted(decimal value) => new(value);
}
