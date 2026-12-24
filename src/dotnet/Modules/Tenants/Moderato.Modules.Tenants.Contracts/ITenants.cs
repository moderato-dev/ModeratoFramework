using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Contracts;

/// <summary>The tenant module for the app's own code, such as a sign-up of its own. It checks no permission: the caller
/// decides who may call it.</summary>
public interface ITenants
{
    /// <summary>Creates a tenant: the same use case as <c>POST /api/moderato/tenants</c>. The tenant is usable as
    /// soon as the call returns.</summary>
    /// <param name="tenant">The new tenant.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The created tenant, or why it was not created.</returns>
    Task<Result<TenantResponse, CreateTenantError>> CreateAsync(
        NewTenant tenant,
        CancellationToken cancellationToken);
}

/// <summary>A tenant to create.</summary>
/// <param name="Slug">The readable name in URLs; unique.</param>
/// <param name="Name">The display name.</param>
public sealed record NewTenant(TenantSlug Slug, string Name)
{
    /// <summary>The ID, for tenants that have one already (moved from configuration, demo data); empty: a new
    /// one.</summary>
    public TenantId? Id { get; init; }
}
