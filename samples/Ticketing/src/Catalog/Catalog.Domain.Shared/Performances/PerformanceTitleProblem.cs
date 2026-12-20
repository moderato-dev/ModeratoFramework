using System.Text.Json.Serialization;

namespace Catalog.Domain.Shared.Performances;

/// <summary>Why a title is not valid (a <c>select</c> key in the translation).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PerformanceTitleProblem>))]
public enum PerformanceTitleProblem
{
    /// <summary>No title, or only spaces.</summary>
    Empty,

    /// <summary>Longer than <see cref="Moderato.Contracts.StringLengths.Name"/>.</summary>
    TooLong,
}
