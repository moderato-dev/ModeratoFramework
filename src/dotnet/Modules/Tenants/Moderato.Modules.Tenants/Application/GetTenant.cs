using Moderato.Modules.Tenants.Contracts;
using Moderato.Modules.Tenants.Domain;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Application;

internal sealed class GetTenant(
    ITenantStore tenants,
    TimeProvider time
)
{
    public async Task<Result<TenantResponse, TenantNotFoundError>> HandleAsync(
        TenantId tenantId,
        CancellationToken cancellationToken) =>
        await tenants.GetAsync(tenantId, cancellationToken).ConfigureAwait(false) is { } tenant
            ? await RespondAsync(tenant, cancellationToken).ConfigureAwait(false)
            : new TenantNotFoundError(tenantId);

    public async Task<TenantResponse> RespondAsync(Tenant tenant, CancellationToken cancellationToken) =>
        tenant.ToResponse(
            await tenants.GetClaimsAsync(tenant.Id, cancellationToken).ConfigureAwait(false),
            time.GetUtcNow());
}
