using System.Text.Json.Serialization;

namespace Reservations.Domain.Shared.Seatings;

/// <summary>Why a performance takes no more holds.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SalesClosedReason>))]
public enum SalesClosedReason
{
    /// <summary>Catalog cancelled the performance.</summary>
    Cancelled,

    /// <summary>Catalog completed the performance.</summary>
    Completed,

    /// <summary>The performance has started.</summary>
    Started,
}
