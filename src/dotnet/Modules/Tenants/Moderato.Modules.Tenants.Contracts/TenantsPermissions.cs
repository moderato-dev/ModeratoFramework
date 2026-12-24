namespace Moderato.Modules.Tenants.Contracts;

/// <summary>The tenant module's permissions, one per action: give them to platform roles only.</summary>
public static class TenantsPermissions
{
    /// <summary>Read a tenant and its former slugs.</summary>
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

    /// <summary>Every permission of the module.</summary>
    public static IReadOnlyList<string> All { get; } = [Read, Create, Rename, Suspend, Resume, ReleaseSlug];
}
