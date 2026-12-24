using Moderato.Modules.Tenants.Contracts;
using Moderato.Modules.Tenants.Domain;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Application;

internal sealed class ChangeTenantStatus(
    ITenantStore tenants,
    GetTenant reader
)
{
    public Task<Result<TenantResponse, ChangeTenantStatusError>> SuspendAsync(
        TenantId tenantId,
        CancellationToken cancellationToken) =>
        ChangeAsync(tenantId, tenant => tenant.Suspend(), cancellationToken);

    public Task<Result<TenantResponse, ChangeTenantStatusError>> ResumeAsync(
        TenantId tenantId,
        CancellationToken cancellationToken) =>
        ChangeAsync(tenantId, tenant => tenant.Resume(), cancellationToken);

    private async Task<Result<TenantResponse, ChangeTenantStatusError>> ChangeAsync(
        TenantId tenantId,
        Action<Tenant> change,
        CancellationToken cancellationToken)
    {
        var tenant = await tenants.GetAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (tenant is null)
            return (ChangeTenantStatusError)new TenantNotFoundError(tenantId);

        var before = tenant.Status;
        change(tenant);
        if (tenant.Status != before)
        {
            var saved = await tenants.SaveAsync(tenant, cancellationToken).ConfigureAwait(false);
            if (saved.IsFailure)
                return (ChangeTenantStatusError)new ConcurrencyConflictError();
        }

        return await reader.RespondAsync(tenant, cancellationToken).ConfigureAwait(false);
    }
}
