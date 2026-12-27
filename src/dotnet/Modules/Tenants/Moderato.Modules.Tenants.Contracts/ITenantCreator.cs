using Moderato.Modules.Tenants.Contracts.Responses;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Contracts;

/// <summary>The tenant module for the app's own code, such as a sign-up of its own. It checks no permission: the caller
/// decides who may call it.</summary>
public interface ITenantCreator
{
    /// <summary>Creates a tenant: the same use case as <c>POST /api/moderato/tenants</c>. The tenant is usable as
    /// soon as the call returns.</summary>
    /// <param name="tenant">The new tenant.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The created tenant, or why it was not created.</returns>
    Task<Result<TenantResponse, CreateTenantError>> CreateAsync(
        NewTenant tenant,
        CancellationToken cancellationToken);

    /// <summary>Creates a tenant and what belongs to it in one transaction: when <paramref name="setUp"/> fails or
    /// throws, nothing is left behind. It gets a scope in the new tenant, runs again when the database asks for a
    /// retry, and calls no other system; every module it writes to has the tenant module's connection
    /// string.</summary>
    Task<Result<TenantResponse, TError>> CreateAsync<TError>(
        NewTenant tenant,
        Func<CreateTenantError, TError> toError,
        Func<IServiceProvider, CancellationToken, Task<Result<TError>>> setUp,
        CancellationToken cancellationToken)
        where TError : notnull;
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
