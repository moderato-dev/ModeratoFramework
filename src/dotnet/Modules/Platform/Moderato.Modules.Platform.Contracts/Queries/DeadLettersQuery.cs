using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;
using Moderato.Modules.Platform.Contracts.Responses;

namespace Moderato.Modules.Platform.Contracts.Queries;

/// <summary>The body of <c>QUERY /api/moderato/platform/dead-letters</c>.</summary>
public sealed record DeadLettersQuery : PageRequest, IQuery<PagedResult<DeadLetterListItem>>
{
    /// <summary>Only messages or only jobs; empty: both.</summary>
    public DeadLetterKind? Kind { get; init; }

    /// <summary>Part of the type or the source.</summary>
    /// <example>payments</example>
    [MaxLength(StringLengths.Default)]
    public string? Search { get; init; }
}
