using Catalog.Domain.Shared.Halls;

namespace Catalog.Application.Contracts.Halls.Responses;

/// <summary>The created hall.</summary>
public sealed record CreateHallResponse
{
    /// <summary>The new hall's ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required HallId HallId { get; init; }
}
