//#if (isLookup)
using System.ComponentModel.DataAnnotations;
//#endif
using Moderato.Contracts;

namespace ModeratoModule.Application.Contracts.ModeratoArea;

//#if (isLookup)
/// <summary>
/// ModeratoFeature: a page of ModeratoArea; the JSON body of HTTP <c>QUERY</c>. Add the filters as properties.
/// </summary>
public sealed record ModeratoFeatureQuery : PageRequest
{
    /// <summary>Part of the name, case-insensitive.</summary>
    /// <example>exam</example>
    [MaxLength(StringLengths.Name)]
    public string? Search { get; init; }
}
//#else
/// <summary>
/// ModeratoFeature: a page of ModeratoArea; bound from the query string. Add the filters as properties.
/// </summary>
public sealed record ModeratoFeatureQuery : PageRequest;
//#endif
