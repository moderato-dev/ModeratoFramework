namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>The <c>code</c> of the Problem Details this package answers with (translation keys).</summary>
public static class TenancyProblemCodes
{
    /// <summary>403: a signed-in request without a tenant on an endpoint that did not opt out.</summary>
    public const string TenantRequired = "tenancy.tenant-required";

    /// <summary>404: no such tenant, or the signed-in user does not belong to it (the same answer, so nobody can find
    /// out which tenants exist).</summary>
    public const string TenantUnknown = "tenancy.tenant-unknown";

    /// <summary>400: the request names two different tenants, for example one in the URL and another in a
    /// header.</summary>
    public const string TenantConflict = "tenancy.tenant-conflict";

    /// <summary>403: an administrator suspended the tenant; nobody gets in, not even to read.</summary>
    public const string TenantSuspended = "tenancy.tenant-suspended";

    /// <summary>The title of the page after a sign-in as a user who does not belong to the requested tenant.</summary>
    public const string TenantNoAccess = "tenancy.tenant-no-access";

    /// <summary>403: a user of a tenant on an endpoint for the platform, whatever the permissions.</summary>
    public const string PlatformUserRequired = "tenancy.platform-user-required";
}
