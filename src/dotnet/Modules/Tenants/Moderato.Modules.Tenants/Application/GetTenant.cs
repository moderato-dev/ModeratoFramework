using Moderato.Contracts;
using Moderato.Modules.Tenants.Contracts.Responses;
using Moderato.Modules.Tenants.Contracts;
using Moderato.Modules.Tenants.Domain;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Application;

internal sealed record GetTenantQuery(TenantId TenantId) : IQuery<Result<TenantResponse, TenantNotFoundError>>;

internal sealed class GetTenant(
    ITenantStore tenants,
    TimeProvider time
) : IQueryHandler<GetTenantQuery, Result<TenantResponse, TenantNotFoundError>>
{
    public async Task<Result<TenantResponse, TenantNotFoundError>> HandleAsync(
        GetTenantQuery query,
        CancellationToken cancellationToken) =>
        await tenants.GetAsync(query.TenantId, cancellationToken).ConfigureAwait(false) is { } tenant
            ? await RespondAsync(tenant, cancellationToken).ConfigureAwait(false)
            : new TenantNotFoundError(query.TenantId);

    public async Task<TenantResponse> RespondAsync(Tenant tenant, CancellationToken cancellationToken) =>
        tenant.ToResponse(
            await tenants.GetClaimsAsync(tenant.Id, cancellationToken).ConfigureAwait(false),
            time.GetUtcNow());
}
