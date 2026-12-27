using System.Text.Json.Serialization;

namespace Catalog.Application.Contracts.Halls.Queries;

/// <summary>The columns halls can be sorted on; the first is the default.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HallSort>))]
public enum HallSort
{
    /// <summary>The name of the hall.</summary>
    Name,

    /// <summary>The number of seats.</summary>
    Capacity,
}
