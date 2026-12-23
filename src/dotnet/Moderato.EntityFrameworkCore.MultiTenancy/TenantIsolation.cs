using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.EntityFrameworkCore.MultiTenancy;

/// <summary>
/// The tenant isolation state of one DbContext: the scope's tenant (from <see cref="ITenantContext"/>) and the explicit
/// bypass for host maintenance. Read by the tenant query filter and the save guard.
/// </summary>
public sealed class TenantIsolation
{
    private readonly ITenantContext _tenantContext;

    /// <summary>Creates the state for a DbContext of the scope of <paramref name="tenantContext"/>.</summary>
    /// <param name="tenantContext">The scope's tenant context.</param>
    public TenantIsolation(ITenantContext tenantContext)
    {
        ArgumentNullException.ThrowIfNull(tenantContext);
        _tenantContext = tenantContext;
    }

    /// <summary>The scope's tenant; <see langword="null"/> in host scope.</summary>
    public TenantId? TenantId => _tenantContext.TenantId;

    /// <summary>Whether <see cref="BypassForHostMaintenance"/> is active.</summary>
    public bool IsBypassed { get; private set; }

    // Null = no tenant predicate (bypassed).
    internal string? TenantFilterMarker => IsBypassed ? null : nameof(TenantFilterMarker);

    // A tenant-owned query in host scope is a bug: it throws instead of returning nothing.
    internal TenantId FilterTenantId =>
        IsBypassed ? default : TenantId ?? throw new InvalidOperationException(
            "A query on tenant-owned rows runs in host scope. Resolve the tenant at the edge (HTTP, message, job), "
            + "create a scope per tenant, or, for cross-tenant maintenance, use "
                + "TenantIsolation.BypassForHostMaintenance(reason).");

    /// <summary>The only way past tenant isolation, for host-scope maintenance: until disposed, every tenant's rows are
    /// read and saved. An added row needs an explicit tenant (<see cref="TenantOwnership.TenantIdProperty"/>). Keep the
    /// block short.</summary>
    /// <exception cref="ArgumentException"><paramref name="reason"/> is empty.</exception>
    /// <exception cref="InvalidOperationException">The scope has a tenant, or a bypass is already active.</exception>
    public IDisposable BypassForHostMaintenance(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (TenantId is { } tenantId)
        {
            throw new InvalidOperationException(
                $"This scope belongs to tenant '{tenantId}': a bypass is for host-scope maintenance only. Run it in a "
                + "scope without a tenant.");
        }

        if (IsBypassed)
            throw new InvalidOperationException(
                "Host maintenance is already active on this DbContext; dispose the bypass first.");

        IsBypassed = true;
        return new Bypass(this);
    }

    private sealed class Bypass(
        TenantIsolation isolation
    ) : IDisposable
    {
        public void Dispose() => isolation.IsBypassed = false;
    }
}
