using System.Text.Json.Serialization;

namespace Catalog.Domain.Shared.Performances;

/// <summary>The kinds of ticket; every zone has a price for each.</summary>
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
