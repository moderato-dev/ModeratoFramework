namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>The <c>code</c> of the Problem Details this package answers with (translation keys).</summary>
public static class TenancyProblemCodes
{
    /// <summary>403: a signed-in request without a tenant on an endpoint that did not opt out.</summary>
    public const string TenantRequired = "tenancy.tenant-required";

    /// <summary>
    /// 403 (or 404, <see cref="TenantResolutionOptions.UnknownTenantStatusCode"/>): not a tenant ID, or not in the
    /// catalog.
    /// </summary>
    public const string TenantUnknown = "tenancy.tenant-unknown";

    /// <summary>403: an administrator suspended the tenant; nobody gets in, not even to read.</summary>
    public const string TenantSuspended = "tenancy.tenant-suspended";

    /// <summary>The title of the page after a sign-in as a user who does not belong to the requested tenant.</summary>
    public const string TenantNoAccess = "tenancy.tenant-no-access";
}
