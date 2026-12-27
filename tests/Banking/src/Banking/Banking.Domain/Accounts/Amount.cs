using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Results;

namespace Banking.Domain.Accounts;

// <snippet:amount>
// hand-written value object: Create for every value from outside, FromStorage does not check again.
public readonly record struct Amount
{
    private Amount(decimal value) => Value = value;

    public decimal Value { get; }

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

    public static Amount FromStorage(decimal value) => new(value);
}
// </snippet:amount>
