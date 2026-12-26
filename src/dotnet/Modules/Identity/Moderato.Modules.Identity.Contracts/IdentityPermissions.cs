namespace Moderato.Modules.Identity.Contracts;

/// <summary>The identity module's permissions, one per action (<c>ManageRoles</c>, <c>ManageUsers</c>).</summary>
public static class IdentityPermissions
{
    /// <summary>Read the roles and the permissions a role can have.</summary>
    public const string RolesRead = "identity.roles.read";

    /// <summary>Create an own role.</summary>
    public const string RolesCreate = "identity.roles.create";

    /// <summary>Copy a role to a new own role.</summary>
    public const string RolesCopy = "identity.roles.copy";

    /// <summary>Change the name, description and permissions of an own role.</summary>
    public const string RolesEdit = "identity.roles.edit";

    /// <summary>Delete an own role; its users lose it.</summary>
    public const string RolesDelete = "identity.roles.delete";

    /// <summary>Switch a static role off.</summary>
    public const string RolesDisable = "identity.roles.disable";

    /// <summary>Switch a static role on again.</summary>
    public const string RolesEnable = "identity.roles.enable";

    /// <summary>Choose which roles every user gets.</summary>
    public const string RolesSetDefault = "identity.roles.set-default";

    /// <summary>Read the roles of a user.</summary>
    public const string RoleAssignmentsRead = "identity.role-assignments.read";

    /// <summary>Give a role to a user.</summary>
    public const string RoleAssignmentsAssign = "identity.role-assignments.assign";

    /// <summary>Take a role from a user.</summary>
    public const string RoleAssignmentsRemove = "identity.role-assignments.remove";

    /// <summary>Read the users of the tenant.</summary>
    public const string UsersRead = "identity.users.read";

    /// <summary>Disable a user: no sign-in, and every session ends.</summary>
    public const string UsersDisable = "identity.users.disable";

    /// <summary>Let a disabled user in again.</summary>
    public const string UsersEnable = "identity.users.enable";

    /// <summary>Change the profile of a local account.</summary>
    public const string UsersEdit = "identity.users.edit";

    /// <summary>Give a local account a one-time password; its old password stops working.</summary>
    public const string UsersSetOneTimePassword = "identity.users.set-one-time-password";

    /// <summary>Reset the second step of a local account that lost it
    /// (<c>AddTwoFactor(…, ways => ways.UseAdministratorReset())</c>).</summary>
    public const string UsersResetTwoFactor = "identity.users.reset-two-factor";

    /// <summary>Invite a person by mail, and see, send again and withdraw invitations
    /// (<c>AddInvitations</c>).</summary>
    public const string UsersInvite = "identity.users.invite";

    /// <summary>Take a login from a user: that account cannot sign in here any more
    /// (<c>AddLoginLinks</c>).</summary>
    public const string UsersRemoveLogin = "identity.users.remove-login";

    /// <summary>Make one user of two (<c>AddLoginLinks(links => links.AllowMerging())</c>).</summary>
    public const string UsersMerge = "identity.users.merge";

    /// <summary>Read where and when a user signed in, with device and IP address.</summary>
    public const string SessionsRead = "identity.sessions.read";

    /// <summary>End the sessions of a user.</summary>
    public const string SessionsEnd = "identity.sessions.end";

    /// <summary>Every permission of the module.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        RolesRead,
        RolesCreate,
        RolesCopy,
        RolesEdit,
        RolesDelete,
        RolesDisable,
        RolesEnable,
        RolesSetDefault,
        RoleAssignmentsRead,
        RoleAssignmentsAssign,
        RoleAssignmentsRemove,
        UsersRead,
        UsersDisable,
        UsersEnable,
        UsersEdit,
        UsersSetOneTimePassword,
        UsersResetTwoFactor,
        UsersInvite,
        UsersRemoveLogin,
        UsersMerge,
        SessionsRead,
        SessionsEnd,
    ];
}
