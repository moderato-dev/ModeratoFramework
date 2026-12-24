using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>Per-endpoint tenant settings.</summary>
public static class TenantEndpointConventionBuilderExtensions
{
    /// <summary>No tenant resolution for these endpoints: webhooks (select the payload's tenant with
    /// <see cref="TenantSelection"/>), tenant management and cross-tenant administration (host scope).</summary>
    /// <typeparam name="TBuilder">An endpoint or group builder.</typeparam>
    /// <param name="builder">The builder.</param>
    /// <returns>The same builder.</returns>
    public static TBuilder SkipTenantResolution<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.WithMetadata(SkipTenantResolutionMetadata.Instance);
    }

    /// <summary>Only for users of the platform, in host scope (<see cref="SkipTenantResolution"/>): a user of a tenant
    /// gets 403 <see cref="TenancyProblemCodes.PlatformUserRequired"/>, whatever the permissions (ADR-0062). Next to
    /// <c>RequireAuthorization</c>, not instead of it.</summary>
    /// <typeparam name="TBuilder">An endpoint or group builder.</typeparam>
    /// <param name="builder">The builder.</param>
    /// <returns>The same builder.</returns>
    public static TBuilder RequirePlatformUser<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.SkipTenantResolution().AddEndpointFilter<TBuilder, PlatformUserFilter>();
    }
}
