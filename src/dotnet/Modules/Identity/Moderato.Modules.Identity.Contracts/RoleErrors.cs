using Moderato.Results;

namespace Moderato.Modules.Identity.Contracts;

/// <summary>No role has this key.</summary>
/// <param name="Role">The key.</param>
public sealed record RoleNotFoundError(string Role) : NotFoundError("identity.role-not-found");

/// <summary>The name is empty or too long.</summary>
public sealed record InvalidRoleNameError() : InvalidError("identity.role-name-invalid");

/// <summary>The app has no such permissions.</summary>
/// <param name="Permissions">The unknown ones.</param>
public sealed record UnknownPermissionsError(IReadOnlyList<string> Permissions)
    : InvalidError("identity.permissions-unknown");

/// <summary>Another role has this name.</summary>
/// <param name="Name">The name.</param>
public sealed record RoleNameTakenError(string Name) : StateConflictError("identity.role-name-taken");

/// <summary>The role comes from code: it cannot be changed or deleted, only switched off or copied.</summary>
/// <param name="Role">The key.</param>
public sealed record StaticRoleReadOnlyError(string Role) : RuleViolationError("identity.role-read-only");

/// <summary>Only a static role can be switched off; delete an own role instead.</summary>
/// <param name="Role">The key.</param>
public sealed record RoleNotStaticError(string Role) : RuleViolationError("identity.role-not-static");

/// <summary>The role is switched off.</summary>
/// <param name="Role">The key.</param>
public sealed record RoleDisabledError(string Role) : RuleViolationError("identity.role-disabled");

/// <summary>The role does not fit the level it is given on.</summary>
/// <param name="Role">The key.</param>
public sealed record RoleLevelError(string Role) : RuleViolationError("identity.role-level");

/// <summary>The signed-in user cannot give permissions that they do not have.</summary>
/// <param name="Permissions">The missing ones.</param>
public sealed record PermissionsNotHeldError(IReadOnlyList<string> Permissions)
    : RuleViolationError("identity.permissions-not-held");

/// <summary>The number of users that would get the role is no longer the confirmed one.</summary>
/// <param name="Users">The number now.</param>
public sealed record DefaultRoleUsersChangedError(int Users)
    : StateConflictError("identity.default-role-users-changed");

/// <summary>The user has the most direct roles allowed on this level: give one role on a higher level.</summary>
/// <param name="Maximum">The limit.</param>
public sealed record TooManyRolesError(int Maximum) : RuleViolationError("identity.too-many-roles");

/// <summary>No user has this ID.</summary>
/// <param name="AppUserId">The ID.</param>
public sealed record UserNotFoundError(Guid AppUserId) : NotFoundError("identity.user-not-found");

/// <summary>Nobody disables their own account.</summary>
public sealed record OwnAccountError() : RuleViolationError("identity.own-account");

/// <summary>The user also has a role on a unit where the signed-in user may not manage users.</summary>
/// <param name="AppUserId">The user.</param>
public sealed record UserOnOtherUnitsError(Guid AppUserId) : RuleViolationError("identity.user-on-other-units");

/// <summary>An identity provider owns the profile: change it there.</summary>
/// <param name="AppUserId">The user.</param>
public sealed record ProfileReadOnlyError(Guid AppUserId) : RuleViolationError("identity.profile-read-only");

/// <summary>The user signs in with an identity provider: there is no password here.</summary>
/// <param name="AppUserId">The user.</param>
public sealed record NoLocalAccountError(Guid AppUserId) : RuleViolationError("identity.no-local-account");

/// <summary>Nobody gives their own account a one-time password: that would skip the old one.</summary>
public sealed record OwnPasswordError() : RuleViolationError("identity.own-password");

/// <summary>The roles for the whole tenant (or app) come from outside the app: change them there.</summary>
public sealed record ExternalRolesError() : RuleViolationError("identity.roles-external");
