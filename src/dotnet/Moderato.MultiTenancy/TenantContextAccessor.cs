using Microsoft.Extensions.Logging;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy;

/// <summary>
/// The settable <see cref="ITenantContext"/> of a DI scope (scoped). Set once per scope by the edge that resolves the
/// tenant (HTTP adapter, context propagation); unset = host scope.
/// </summary>
public sealed class TenantContextAccessor : ITenantContext
{
    private Task<TenantInfo?>? _lookup;

    /// <inheritdoc/>
    public TenantId? TenantId { get; private set; }

    // Empty while the catalog is still looking, or for a tenant it does not know: a log line never waits for it.
    internal TenantSlug? Slug => _lookup is { IsCompletedSuccessfully: true, Result: { } tenant } ? tenant.Slug : null;

    /// <summary>Puts this scope in tenant scope. Setting the same tenant again is allowed; another tenant is an
    /// error.</summary>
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

    /// <summary>Puts this scope in the scope of a tenant the caller already looked up: the logs show its slug next to
    /// the ID (<see cref="BeginLogScope"/>).</summary>
    /// <param name="tenant">The tenant.</param>
    /// <exception cref="InvalidOperationException">The scope already belongs to another tenant.</exception>
    public void Set(TenantInfo tenant)
    {
        ArgumentNullException.ThrowIfNull(tenant);

        Set(tenant.Id);
        _lookup = Task.FromResult<TenantInfo?>(tenant);
    }

    /// <summary>Adds <c>TenantId</c> and <c>TenantSlug</c> to every log line until disposed, from the moment this
    /// scope has a tenant.</summary>
    /// <param name="logger">Any logger: scopes are shared by all categories.</param>
    /// <returns>Ends the log scope; <see langword="null"/> when the logger keeps no scopes.</returns>
    public IDisposable? BeginLogScope(ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);

        return logger.BeginScope(new TenantLogScope(this));
    }

    internal void LookUpSlug(ITenantCatalog catalog)
    {
        if (TenantId is { } tenantId)
            _lookup = catalog.FindAsync(tenantId, CancellationToken.None);
    }
}
