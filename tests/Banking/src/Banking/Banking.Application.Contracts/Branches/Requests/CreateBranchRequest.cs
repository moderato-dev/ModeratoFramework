using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;
using Moderato.Units.Primitives;

namespace Banking.Application.Contracts.Branches.Requests;

/// <summary>Opens a branch in a region.</summary>
public sealed record CreateBranchRequest
{
    /// <summary>The readable name in URLs; unique in the region.</summary>
    /// <example>ghent</example>
    public required UnitSlug Slug { get; init; }

    /// <summary>The name people read.</summary>
    /// <example>Ghent Korenmarkt</example>
    [Required, MaxLength(StringLengths.Name)]
    public required string Name { get; init; }
}
