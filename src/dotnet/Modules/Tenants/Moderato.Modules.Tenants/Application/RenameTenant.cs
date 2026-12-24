using Moderato.Modules.Tenants.Contracts;
using Moderato.Modules.Tenants.Domain;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Application;

internal sealed class RenameTenant(
    ITenantStore tenants,
    GetTenant reader,
    OldSlugPolicy oldSlugs,
    TimeProvider time
)
{
    public async Task<Result<TenantResponse, RenameTenantError>> HandleAsync(
        TenantId tenantId,
        RenameTenantRequest request,
        long expectedVersion,
        CancellationToken cancellationToken)
    {
        if (!Tenant.IsValidName(request.Name))
            return (RenameTenantError)new InvalidTenantNameError();

        var tenant = await tenants.GetAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (tenant is null)
            return (RenameTenantError)new TenantNotFoundError(tenantId);

        if (tenant.Version != expectedVersion)
            return (RenameTenantError)new StaleVersionError(expectedVersion, tenant.Version);

        var oldSlug = tenant.Slug;
        tenant.Rename(request.Slug, request.Name);
        if (request.Slug != oldSlug)
        {
            if (!await TryClaimAsync(tenant, cancellationToken).ConfigureAwait(false))
                return (RenameTenantError)new TenantSlugTakenError(request.Slug);

            await RetireAsync(oldSlug, cancellationToken).ConfigureAwait(false);
        }

        var saved = await tenants.SaveAsync(tenant, cancellationToken).ConfigureAwait(false);
        if (saved.IsFailure)
            return (RenameTenantError)saved.Error;

        return await reader.RespondAsync(tenant, cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> TryClaimAsync(Tenant tenant, CancellationToken cancellationToken)
    {
        var claim = await tenants.GetClaimAsync(tenant.Slug, cancellationToken).ConfigureAwait(false);
        if (claim is null)
        {
            tenants.Add(SlugClaim.Of(tenant));
            return true;
        }

        if (!claim.CanBeTakenBy(tenant.Id, time.GetUtcNow()))
            return false;

        claim.Take(tenant.Id);
        return true;
    }

    private async Task RetireAsync(TenantSlug oldSlug, CancellationToken cancellationToken)
    {
        if (await tenants.GetClaimAsync(oldSlug, cancellationToken).ConfigureAwait(false) is not { } claim)
            return;

        if (oldSlugs.IsKept)
            claim.Retire(time.GetUtcNow() + oldSlugs.FreeAfter);
        else
            tenants.Remove(claim);
    }
}
