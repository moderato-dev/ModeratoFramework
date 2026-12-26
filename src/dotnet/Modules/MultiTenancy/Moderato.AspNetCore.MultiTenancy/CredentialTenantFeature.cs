namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>The one tenant the credential of this request is for, set by an authentication handler. It is the tenant of
/// the request when no <see cref="ITenantResolver"/> names one.</summary>
/// <param name="tenantId">The tenant ID as the credential has it.</param>
public sealed class CredentialTenantFeature(
    string tenantId
)
{
    /// <summary>The tenant ID.</summary>
    public string TenantId { get; } = tenantId;
}
