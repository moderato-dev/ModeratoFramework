using System.ComponentModel.DataAnnotations;
using Catalog.Domain.Shared.Halls;
using Moderato.Contracts;

namespace Catalog.Application.Contracts.Halls;

/// <summary>A page of halls, by name (then ID); bound from the query string.</summary>
public sealed record ListHallsQuery : PageRequest
{
    /// <summary>Part of the name, case-insensitive.</summary>
    /// <example>main</example>
    [MaxLength(HallConstants.NameMaxLength)]
    public string? Search { get; init; }
}
