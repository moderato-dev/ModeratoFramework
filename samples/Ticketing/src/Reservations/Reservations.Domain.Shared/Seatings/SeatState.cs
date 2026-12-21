using System.Text.Json.Serialization;

namespace Reservations.Domain.Shared.Seatings;

/// <summary>
/// Where a seat of a performance is: free, held by an order until a time, or sold. A hold that has lapsed counts as
/// free.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<SeatState>))]
public enum SeatState
{
    /// <summary>Anyone may hold it.</summary>
    Free,

    /// <summary>Held by an order until its hold lapses.</summary>
    Held,

    /// <summary>Paid for.</summary>
    Sold,
}
