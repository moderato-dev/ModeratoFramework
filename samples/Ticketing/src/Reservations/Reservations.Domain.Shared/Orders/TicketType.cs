using System.Text.Json.Serialization;

namespace Reservations.Domain.Shared.Orders;

/// <summary>
/// The kind of ticket on an order line: the same names as Catalog's price list (Adult, Child, Senior, Student).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<TicketType>))]
public enum TicketType
{
    /// <summary>Full price.</summary>
    Adult,

    /// <summary>Children.</summary>
    Child,

    /// <summary>Seniors.</summary>
    Senior,

    /// <summary>Students.</summary>
    Student,
}
