using Moderato.Units.Primitives;

namespace Banking.Application.Contracts.Branches.Responses;

/// <summary>The new branch.</summary>
public sealed record CreateBranchResponse
{
    /// <summary>Its ID: links and references store this, never the slug.</summary>
    /// <example>0193c000-0000-7000-8000-000000000001</example>
    public required UnitId BranchId { get; init; }
}
