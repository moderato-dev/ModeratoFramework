using Moderato.MultiTenancy.Primitives;

namespace Moderato.Files;

internal sealed class SharedTenantContainers : ITenantFileIsolation
{
    private static readonly Task<TenantFileIsolation> Shared =
        Task.FromResult<TenantFileIsolation>(new SharedContainers());

    public Task<TenantFileIsolation> FindAsync(TenantId tenantId, CancellationToken cancellationToken) => Shared;
}
