using System.Text.Json.Serialization;

namespace Catalog.Domain.Shared.Halls;

/// <summary>Why a hall name is not valid (a <c>select</c> key in the translation).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HallNameProblem>))]
public enum HallNameProblem
{
    /// <summary>No name, or only spaces.</summary>
    Empty,

    /// <summary>Longer than <see cref="Moderato.Contracts.StringLengths.Name"/>.</summary>
    TooLong,
}
