using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;
using ModeratoModule.Application.Contracts.ModeratoArea.Responses;

namespace ModeratoModule.Application.Contracts.ModeratoArea.Queries;

/// <summary>
//#if (isLookup)
/// ModeratoFeature: a page of ModeratoArea; the JSON body of HTTP <c>QUERY</c>. Add the filters as properties.
//#else
/// ModeratoFeature: a page of ModeratoArea; bound from the query string. Add the filters as properties.
//#endif
/// </summary>
public sealed record ModeratoFeatureQuery : PageRequest, IQuery<PagedResult<ModeratoFeatureItem>>
{
    /// <summary>Part of the name, case-insensitive.</summary>
    /// <example>exam</example>
    [MaxLength(StringLengths.Name)]
    public string? Search { get; init; }
}
