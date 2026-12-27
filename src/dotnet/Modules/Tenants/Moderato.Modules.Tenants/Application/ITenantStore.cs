using Microsoft.Extensions.DependencyInjection;
using Moderato.Contracts;
using Moderato.Modules.Tenants.Contracts.Queries;
using Moderato.Modules.Tenants.Contracts.Responses;
using Moderato.Modules.Tenants.Domain;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Application;

internal interface ITenantStore
{
    Task<Tenant?> GetAsync(TenantId tenantId, CancellationToken cancellationToken);

    Task<PagedResult<TenantListItem>> SearchAsync(TenantsQuery query, CancellationToken cancellationToken);

    Task<SlugClaim?> GetClaimAsync(TenantSlug slug, CancellationToken cancellationToken);

    Task<IReadOnlyList<SlugClaim>> GetClaimsAsync(TenantId tenantId, CancellationToken cancellationToken);

    void Add(SlugClaim claim);

    void Remove(SlugClaim claim);

    Task<Result<SaveTenantError>> SaveAsync(Tenant tenant, CancellationToken cancellationToken);

    // One transaction over the DbContexts of every module the work saves with; a failure rolls all of it back.
    Task<Result<T, TError>> InTransactionAsync<T, TError>(
        Func<CancellationToken, Task<Result<T, TError>>> work,
        CancellationToken cancellationToken)
        where T : notnull
        where TError : notnull;
}

internal interface ITenantScopes
{
    // A new scope in the tenant, for the user of this one.
    AsyncServiceScope Open(TenantInfo tenant);
}
