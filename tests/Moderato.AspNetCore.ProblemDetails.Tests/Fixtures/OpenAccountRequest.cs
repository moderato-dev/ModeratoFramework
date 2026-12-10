using System.ComponentModel.DataAnnotations;

namespace Moderato.AspNetCore.ProblemDetails.Tests.Fixtures;

public sealed record OpenAccountRequest
{
    /// <example>Holiday savings</example>
    [Required, MaxLength(20), RegularExpression("^[A-Za-z ]+$")]
    public required string Name { get; init; }

    /// <example>[]</example>
    public IReadOnlyList<AccountHolder> Holders { get; init; } = [];
}

public sealed record AccountHolder
{
    /// <example>jan@example.com</example>
    [Required, EmailAddress]
    public required string Email { get; init; }
}

public sealed record OpenAccountResponse
{
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required Guid AccountId { get; init; }
}
