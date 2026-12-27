using Moderato.Results;

namespace Moderato.Modules.Identity.Contracts;

/// <summary>The app has no such roles.</summary>
/// <param name="Roles">The unknown ones.</param>
public sealed record UnknownRolesError(IReadOnlyList<string> Roles) : InvalidError("identity.roles-unknown");

/// <summary>The app or the platform asks a second step for these roles: nobody can ask less.</summary>
/// <param name="Roles">The roles that were left out.</param>
public sealed record SignInRequirementFixedError(IReadOnlyList<string> Roles)
    : RuleViolationError("identity.sign-in-requirement-fixed");
