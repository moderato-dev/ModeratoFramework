namespace Moderato.Modules.Tenants.Contracts;

/// <summary>The tenant module's permissions, one per action: give them to platform roles only.</summary>
public static class TenantsPermissions
{
    /// <summary>List the tenants, and read a tenant and its former slugs.</summary>
    public const string Read = "tenants.read";

    /// <summary>Create a tenant.</summary>
    public const string Create = "tenants.create";

    /// <summary>Change the name and the slug of a tenant.</summary>
    public const string Rename = "tenants.rename";

    /// <summary>Suspend a tenant: nobody gets in, the data is kept.</summary>
    public const string Suspend = "tenants.suspend";

    /// <summary>Lift the suspension of a tenant.</summary>
    public const string Resume = "tenants.resume";

    /// <summary>Release a former slug, so that it can be claimed again.</summary>
    public const string ReleaseSlug = "tenants.release-slug";

    /// <summary>Read the users of a tenant: who they are, never the data of the tenant.</summary>
    public const string UsersRead = "tenants.users.read";

    /// <summary>Disable a user of a tenant: no sign-in, and the session ends.</summary>
    public const string UsersDisable = "tenants.users.disable";

    /// <summary>Let a disabled user of a tenant in again.</summary>
    public const string UsersEnable = "tenants.users.enable";

    /// <summary>Read the profile of the own tenant: name and contact. A tenant role, not a platform one.</summary>
    public const string ProfileRead = "tenants.profile.read";

    /// <summary>Change the profile of the own tenant. A tenant role, not a platform one.</summary>
    public const string ProfileEdit = "tenants.profile.edit";

    /// <summary>The permissions for platform roles: all but the profile of the own tenant, which a platform request
    /// (no tenant) does not have.</summary>
    public static IReadOnlyList<string> Platform { get; } =
    [
        Read,
        Create,
        Rename,
        Suspend,
        Resume,
        ReleaseSlug,
        UsersRead,
        UsersDisable,
        UsersEnable,
    ];

    /// <summary>Every permission of the module: what the module registers.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        Read,
        Create,
        Rename,
        Suspend,
        Resume,
        ReleaseSlug,
        UsersRead,
        UsersDisable,
        UsersEnable,
        ProfileRead,
        ProfileEdit,
    ];
}
