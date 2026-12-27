using Moderato.MultiTenancy.Primitives;

namespace Catalog.Application.Contracts.SigningUp.Responses;

/// <summary>The new organisation.</summary>
public sealed record SignUpResponse
{
    /// <summary>The organisation's ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required TenantId TenantId { get; init; }

    /// <summary>Where the first admin signs in.</summary>
    /// <example>/bff/login?tenant=0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required string SignInPath { get; init; }
}
