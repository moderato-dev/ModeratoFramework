namespace Moderato.MultiTenancy.Primitives;

/// <summary>Whether a tenant is in use.</summary>
public enum TenantStatus
{
    /// <summary>In use.</summary>
    Active,

    /// <summary>
    /// No access at all, not even read; the data is kept. Sessions end, requests are refused, jobs and outgoing
    /// messages wait.
    /// </summary>
    Suspended,
}
