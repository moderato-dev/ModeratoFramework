using System.ComponentModel.DataAnnotations;

namespace Moderato.Contracts;

/// <summary>
/// Paging parameters of a list or search request. Extend it with filters: <c>public sealed record MyQuery :
/// PageRequest</c>.
/// </summary>
public record PageRequest
{
    /// <summary>The page requested when none is given.</summary>
    public const int DefaultPage = 1;

    /// <summary>The page size used when none is given.</summary>
    public const int DefaultPageSize = 25;

    /// <summary>The largest page size allowed; more is a 400.</summary>
    public const int MaxPageSize = 100;

    /// <summary>The 1-based page number.</summary>
    /// <example>1</example>
    [Range(1, int.MaxValue)]
    public int Page { get; init; } = DefaultPage;

    /// <summary>The number of items per page, 1 to <see cref="MaxPageSize"/>.</summary>
    /// <example>25</example>
    [Range(1, MaxPageSize)]
    public int PageSize { get; init; } = DefaultPageSize;
}
