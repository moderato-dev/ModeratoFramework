using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy.Abstractions;

/// <summary>
/// The known tenants: per-tenant recurring jobs enumerate them, the edges check that a resolved tenant exists.
/// Implementations: configuration (<c>Moderato.MultiTenancy</c>) or a tenant management module. Asked for every
/// request, message and job (also for the slug in the logs, beside other work of the scope): answer from memory.
/// </summary>
public interface ITenantCatalog
{
    /// <summary>Lists all tenants.</summary>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    /// <returns>The tenants, ordered by ID.</returns>
    Task<IReadOnlyList<TenantInfo>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>Finds one tenant.</summary>
    /// <param name="tenantId">The tenant ID.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    /// <returns>The tenant, or <see langword="null"/> when it is unknown.</returns>
    Task<TenantInfo?> FindAsync(TenantId tenantId, CancellationToken cancellationToken);

    /// <summary>Finds the tenant of a slug, also of a former one that still redirects: when the found tenant's
    /// <see cref="TenantInfo.Slug"/> differs from <paramref name="slug"/>, redirect to it.</summary>
    /// <param name="slug">The slug, as in a URL.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    /// <returns>The tenant, or <see langword="null"/> when the slug is unknown or free.</returns>
    async Task<TenantInfo?> FindBySlugAsync(TenantSlug slug, CancellationToken cancellationToken) =>
        (await GetAllAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(tenant => tenant.Slug == slug);
}
