using System.Text.Json.Serialization;

namespace Moderato.Contracts;

/// <summary>The order of a sorted list. Beside it a list request has its own enum with the columns it sorts
/// on.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SortDirection>))]
public enum SortDirection
{
    /// <summary>Lowest value first.</summary>
    Ascending,

    /// <summary>Highest value first.</summary>
    Descending,
}
