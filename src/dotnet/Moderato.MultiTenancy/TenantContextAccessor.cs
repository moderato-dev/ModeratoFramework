using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy;

/// <summary>
/// The settable <see cref="ITenantContext"/> of a DI scope (scoped). Set once per scope by the edge that resolves the
/// tenant (HTTP adapter, context propagation); unset = host scope.
/// </summary>
public sealed class TenantContextAccessor : ITenantContext
{
    /// <inheritdoc/>
    public TenantId? TenantId { get; private set; }

    /// <summary>
    /// Puts this scope in tenant scope. Setting the same tenant again is allowed; another tenant is an error.
    /// </summary>
    /// <param name="tenantId">The tenant.</param>
    /// <exception cref="ArgumentException"><paramref name="tenantId"/> is <see langword="default"/>.</exception>
    /// <exception cref="InvalidOperationException">The scope already belongs to another tenant.</exception>
    public void Set(TenantId tenantId)
    {
        if (tenantId == default)
        {
            throw new ArgumentException("The default tenant ID is not a tenant.", nameof(tenantId));
        }

        if (TenantId is { } current && current != tenantId)
        {
            throw new InvalidOperationException(
                $"This scope already belongs to tenant '{current}'; a scope belongs to one tenant. Create a scope per "
                + "tenant.");
        }

        TenantId = tenantId;
    }
}
