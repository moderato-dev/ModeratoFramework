using Moderato.Results;
using Payments.Domain.Shared.Payments;
using Payments.Domain.Shared.Payments.Errors;

namespace Payments.Domain.Payments;

public sealed record Money
{
    private Money(int amountInCents, string currency)
    {
        AmountInCents = amountInCents;
        Currency = currency;
    }

    public int AmountInCents { get; }

    public string Currency { get; }

    public static Result<Money, PaymentErrors.InvalidMoney> Create(int amountInCents, string currency)
    {
        if (amountInCents <= 0)
            return new PaymentErrors.InvalidMoney(MoneyProblem.NotPositive);

        if (currency.Length != PaymentConstants.CurrencyLength || !currency.All(char.IsAsciiLetterUpper))
            return new PaymentErrors.InvalidMoney(MoneyProblem.UnknownCurrency);

        return new Money(amountInCents, currency);
    }
}
