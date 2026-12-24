using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Modules.Tenants.Application;
using Moderato.Modules.Tenants.Contracts;
using Moderato.Modules.Tenants.Domain;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Infrastructure;

internal sealed class TenantStore(
    TenantsDbContext db,
    DatabaseTenantCatalog catalog
) : ITenantStore
{
    private const int DuplicateKey = 2627;
    private const int DuplicateIndexKey = 2601;

    public Task<Tenant?> GetAsync(TenantId tenantId, CancellationToken cancellationToken) =>
        db.Tenants.SingleOrDefaultAsync(tenant => tenant.Id == tenantId, cancellationToken);

    public Task<SlugClaim?> GetClaimAsync(TenantSlug slug, CancellationToken cancellationToken) =>
        db.SlugClaims.SingleOrDefaultAsync(claim => claim.Slug == slug, cancellationToken);

    public async Task<IReadOnlyList<SlugClaim>> GetClaimsAsync(
        TenantId tenantId,
        CancellationToken cancellationToken) =>
        await db.SlugClaims.AsNoTracking().Where(claim => claim.TenantId == tenantId).ToListAsync(
            cancellationToken).ConfigureAwait(false);

    public void Add(SlugClaim claim) => db.SlugClaims.Add(claim);

    public void Remove(SlugClaim claim) => db.SlugClaims.Remove(claim);

    public async Task<Result<SaveTenantError>> SaveAsync(Tenant tenant, CancellationToken cancellationToken)
    {
        try
        {
            var saved = await db.SaveAggregateAsync(tenant, cancellationToken).ConfigureAwait(false);
            if (saved.IsFailure)
            {
                db.ChangeTracker.Clear();
                return (SaveTenantError)saved.Error;
            }
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqlException { Number: DuplicateKey or DuplicateIndexKey })
        {
            // What failed must not be saved again by the next call in this scope.
            db.ChangeTracker.Clear();
            return (SaveTenantError)new TenantSlugTakenError(tenant.Slug);
        }

        catalog.Evict(tenant.Id);
        return new Success();
    }
}
