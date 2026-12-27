namespace Moderato.MultiTenancy.AspNetCore;

/// <summary>
/// Endpoint metadata of <see cref="TenantEndpointConventionBuilderExtensions.SkipTenantResolution{TBuilder}"/>: the
/// request stays in host scope until the endpoint selects a tenant (<see cref="TenantSelection"/>).
/// </summary>
public sealed class SkipTenantResolutionMetadata
{
    private SkipTenantResolutionMetadata()
    {
    }

    /// <summary>The one instance.</summary>
    public static SkipTenantResolutionMetadata Instance { get; } = new();
}
