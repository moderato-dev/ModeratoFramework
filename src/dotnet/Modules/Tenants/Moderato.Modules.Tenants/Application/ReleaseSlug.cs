using Moderato.Modules.Tenants.Contracts;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Application;

internal sealed class ReleaseSlug(
    ITenantStore tenants
)
{
    public async Task<Result<ReleaseSlugError>> HandleAsync(TenantSlug slug, CancellationToken cancellationToken)
    {
        var claim = await tenants.GetClaimAsync(slug, cancellationToken).ConfigureAwait(false);
        if (claim is null || await tenants.GetAsync(
            claim.TenantId,
            cancellationToken).ConfigureAwait(false) is not { } tenant)
        {
            return new TenantSlugNotFoundError(slug);
        }

        if (tenant.Slug == slug)
            return new TenantSlugInUseError(slug);

        tenants.Remove(claim);
        // Saved with the tenant: its version stops a rename back to this slug at the same moment.
        var saved = await tenants.SaveAsync(tenant, cancellationToken).ConfigureAwait(false);
        return saved.IsFailure ? new ConcurrencyConflictError() : new Success();
    }
}
