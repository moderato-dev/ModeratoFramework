using System.Text.Json.Serialization;

namespace Payments.Domain.Shared.Payments;

[JsonConverter(typeof(JsonStringEnumConverter<MoneyProblem>))]
public enum MoneyProblem
{
    NotPositive,
    UnknownCurrency,
}
