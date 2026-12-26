using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>Explicit tenant choice for endpoints that skip resolution
/// (<see cref="TenantEndpointConventionBuilderExtensions.SkipTenantResolution{TBuilder}"/>), e.g. an anonymous webhook
/// whose payload names the tenant. Scoped.</summary>
/// <param name="accessor">The request's tenant context.</param>
/// <param name="catalog">The known tenants.</param>
public sealed class TenantSelection(
    TenantContextAccessor accessor,
    ITenantCatalog catalog
)
{
    /// <summary>Puts the request in <paramref name="tenantId"/> when it is the ID (GUID) of a known tenant.</summary>
    /// <param name="tenantId">The tenant ID from the payload.</param>
    /// <param name="cancellationToken">Cancels the catalog lookup.</param>
    /// <returns>Whether the tenant was selected; <see langword="false"/> = answer 404, do not process.</returns>
    /// <exception cref="InvalidOperationException">The request already runs in another tenant.</exception>
    public async Task<bool> TrySelectAsync(string? tenantId, CancellationToken cancellationToken)
    {
        if (!TenantId.TryParse(tenantId, null, out var id)
            || await catalog.FindAsync(id, cancellationToken) is not { IsSuspended: false } tenant)
        {
            return false;
        }

        accessor.Set(tenant);
        return true;
    }
}
