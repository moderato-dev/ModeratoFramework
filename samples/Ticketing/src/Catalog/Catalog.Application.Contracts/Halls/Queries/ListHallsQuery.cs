using System.ComponentModel.DataAnnotations;
using Catalog.Application.Contracts.Halls.Responses;
using Moderato.Contracts;

namespace Catalog.Application.Contracts.Halls.Queries;

/// <summary>A page of halls, by name unless asked otherwise (then ID); bound from the query string.</summary>
public sealed record ListHallsQuery : PageRequest, IQuery<PagedResult<HallListItem>>
{
    /// <summary>Part of the name, case-insensitive.</summary>
    /// <example>main</example>
    [MaxLength(StringLengths.Name)]
    public string? Search { get; init; }

    /// <summary>The column to sort on.</summary>
    /// <example>Capacity</example>
    public HallSort Sort { get; init; }

    /// <summary>The order of that column.</summary>
    /// <example>Descending</example>
    public SortDirection Direction { get; init; }
}
