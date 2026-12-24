using Moderato.Context;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy;

internal sealed class SuspendedTenantGate(
    ITenantCatalog? catalog
) : IContextGate
{
    public async ValueTask<bool> IsOpenAsync(
        IReadOnlyDictionary<string, string> headers,
        CancellationToken cancellationToken) =>
        catalog is null
        || !headers.TryGetValue(ContextHeaders.TenantId, out var value)
        || !TenantId.TryParse(value, null, out var tenantId)
        || await catalog.FindAsync(tenantId, cancellationToken).ConfigureAwait(false) is not { IsSuspended: true };
}
