using System.Transactions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.EntityFrameworkCore.Querying;
using Moderato.Modules.Tenants.Application;
using Moderato.Modules.Tenants.Contracts.Queries;
using Moderato.Modules.Tenants.Contracts.Responses;
using Moderato.Modules.Tenants.Contracts;
using Moderato.Modules.Tenants.Domain;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Infrastructure.Database;

internal sealed class TenantStore(
    TenantsDbContext db,
    DatabaseTenantCatalog catalog
) : ITenantStore
{
    private const int DuplicateKey = 2627;
    private const int DuplicateIndexKey = 2601;

    public Task<Tenant?> GetAsync(TenantId tenantId, CancellationToken cancellationToken) =>
        db.Tenants.SingleOrDefaultAsync(tenant => tenant.Id == tenantId, cancellationToken);

    public Task<PagedResult<TenantListItem>> SearchAsync(TenantsQuery query, CancellationToken cancellationToken)
    {
        var search = query.Search?.Trim();
        return db.Tenants.AsNoTracking()
            .WhereIf(
                !string.IsNullOrEmpty(search),
                tenant => tenant.Name.Contains(search!) || ((string)(object)tenant.Slug).Contains(search!))
            .WhereIf(
                query.IsSuspended is not null,
                tenant => (tenant.Status == TenantStatus.Suspended) == query.IsSuspended)
            .OrderBy(tenant => tenant.Name)
            .ThenBy(tenant => tenant.Id)
            .ToPagedResultAsync(
                query,
                tenant => new TenantListItem
                {
                    TenantId = tenant.Id,
                    Slug = tenant.Slug,
                    Name = tenant.Name,
                    IsSuspended = tenant.Status == TenantStatus.Suspended,
                },
                cancellationToken);
    }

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
                return saved.Failure;
            }
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqlException { Number: DuplicateKey or DuplicateIndexKey })
        {
            // What failed must not be saved again by the next call in this scope.
            db.ChangeTracker.Clear();
            return new TenantSlugTakenError(tenant.Slug);
        }

        catalog.Evict(tenant.Id);
        return new Success();
    }

    // Ambient, because each module has a DbContext of its own: with one connection string they share one connection.
    public Task<Result<T, TError>> InTransactionAsync<T, TError>(
        Func<CancellationToken, Task<Result<T, TError>>> work,
        CancellationToken cancellationToken)
        where T : notnull
        where TError : notnull =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(
            async token =>
            {
                db.ChangeTracker.Clear();
                try
                {
                    using var transaction = new TransactionScope(
                        TransactionScopeOption.Required,
                        new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted },
                        TransactionScopeAsyncFlowOption.Enabled);
                    var result = await work(token).ConfigureAwait(false);
                    if (result.IsSuccess)
                        transaction.Complete();
                    return result;
                }
                finally
                {
                    // What was rolled back must not be found, in this scope or in the catalog.
                    var tenants = db.Tenants.Local.Select(tenant => tenant.Id).ToList();
                    db.ChangeTracker.Clear();
                    tenants.ForEach(catalog.Evict);
                }
            },
            cancellationToken);
}
