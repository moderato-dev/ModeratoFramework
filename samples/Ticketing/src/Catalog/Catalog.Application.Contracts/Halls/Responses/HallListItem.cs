using Catalog.Domain.Shared.Halls;

namespace Catalog.Application.Contracts.Halls.Responses;

/// <summary>A hall in a list.</summary>
public sealed record HallListItem
{
    /// <summary>The hall's ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required HallId HallId { get; init; }

    /// <summary>The hall's name.</summary>
    /// <example>Main hall</example>
    public required string Name { get; init; }

    /// <summary>The number of seats.</summary>
    /// <example>3</example>
    public required int Capacity { get; init; }
}
