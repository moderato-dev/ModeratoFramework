using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;
using Moderato.Units.Primitives;

namespace Banking.Application.Contracts.Branches.Requests;

/// <summary>Changes the name and the slug of a branch.</summary>
public sealed record RenameBranchRequest
{
    /// <summary>The readable name in URLs; the old one keeps redirecting.</summary>
    /// <example>ghent-centre</example>
    public required UnitSlug Slug { get; init; }

    /// <summary>The name people read.</summary>
    /// <example>Ghent Centre</example>
    [Required, MaxLength(StringLengths.Name)]
    public required string Name { get; init; }
}
