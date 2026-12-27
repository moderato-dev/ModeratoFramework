using System.Text.Json.Serialization;

namespace Catalog.Domain.Shared.Performances;

/// <summary>Why a price is not valid (a <c>select</c> key in the translation).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PriceProblem>))]
public enum PriceProblem
{
    /// <summary>No zone, or only spaces.</summary>
    NoZone,

    /// <summary>Negative, or more than <see cref="PerformanceConstants.MaxPriceInCents"/>.</summary>
    OutOfRange,
}
