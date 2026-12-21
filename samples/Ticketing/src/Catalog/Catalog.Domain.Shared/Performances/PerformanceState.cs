using System.Text.Json.Serialization;

namespace Catalog.Domain.Shared.Performances;

/// <summary>
/// Where a performance is in its life: Draft → OnSale → Cancelled or Completed (a draft can be cancelled too).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<PerformanceState>))]
public enum PerformanceState
{
    /// <summary>Scheduled; times and prices can still change; no tickets sold.</summary>
    Draft,

    /// <summary>Tickets are on sale; the price list and the times are fixed.</summary>
    OnSale,

    /// <summary>Cancelled before it started.</summary>
    Cancelled,

    /// <summary>Took place: ended while on sale.</summary>
    Completed,
}
