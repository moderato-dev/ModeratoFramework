using Moderato.Results;

namespace Moderato.Modules.Identity.Contracts;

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

/// <summary>Changes which roles need a second step.</summary>
public sealed record ChangeSignInRequirementsRequest
{
    /// <summary>The keys of every role that needs one, those of the app included.</summary>
    /// <example>["teller"]</example>
    public required IReadOnlyList<string> SecondStepRoles { get; init; }
}

/// <summary>The app has no such roles.</summary>
/// <param name="Roles">The unknown ones.</param>
public sealed record UnknownRolesError(IReadOnlyList<string> Roles) : InvalidError("identity.roles-unknown");

/// <summary>The app or the platform asks a second step for these roles: nobody can ask less.</summary>
/// <param name="Roles">The roles that were left out.</param>
public sealed record SignInRequirementFixedError(IReadOnlyList<string> Roles)
    : RuleViolationError("identity.sign-in-requirement-fixed");
