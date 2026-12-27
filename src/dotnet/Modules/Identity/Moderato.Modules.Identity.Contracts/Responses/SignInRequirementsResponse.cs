namespace Moderato.Modules.Identity.Contracts.Responses;

/// <summary>Which roles need a second step at the sign-in.</summary>
public sealed record SignInRequirementsResponse
{
    /// <summary>The roles of the tenant (or app).</summary>
    public required IReadOnlyList<RoleSignInRequirement> Roles { get; init; }
}

/// <summary>The sign-in requirement of one role.</summary>
public sealed record RoleSignInRequirement
{
    /// <summary>The key of the role.</summary>
    /// <example>teller</example>
    public required string Role { get; init; }

    /// <summary>The name of the role.</summary>
    /// <example>teller</example>
    public required string Name { get; init; }

    /// <summary>Whether users with this role need a second step.</summary>
    /// <example>true</example>
    public required bool HasSecondStep { get; init; }

    /// <summary>Whether the app or the platform asks it: it cannot be taken away here.</summary>
    /// <example>false</example>
    public required bool IsFixed { get; init; }
}
