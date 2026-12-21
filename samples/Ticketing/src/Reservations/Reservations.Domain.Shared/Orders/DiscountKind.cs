using System.Text.Json.Serialization;

namespace Reservations.Domain.Shared.Orders;

/// <summary>The discount an order gets: the best single one, never both.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<DiscountKind>))]
public enum DiscountKind
{
    /// <summary>
    /// The group discount: at least <see cref="OrderConstants.GroupDiscountMinimumTickets"/> tickets.
    /// </summary>
    Group,

    /// <summary>A discount code.</summary>
    Code,
}
