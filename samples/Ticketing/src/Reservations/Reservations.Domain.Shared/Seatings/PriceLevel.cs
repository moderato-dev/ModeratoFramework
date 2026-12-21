using System.Text.Json.Serialization;

namespace Reservations.Domain.Shared.Seatings;

/// <summary>
/// The demand level of a performance: a factor on Catalog's base prices (Low 0.90, Normal 1.00, High 1.15, Peak 1.30).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<PriceLevel>))]
public enum PriceLevel
{
    /// <summary>Little demand, far out: 0.90.</summary>
    Low,

    /// <summary>The base price: 1.00.</summary>
    Normal,

    /// <summary>Selling well: 1.15.</summary>
    High,

    /// <summary>Nearly sold out: 1.30.</summary>
    Peak,
}
