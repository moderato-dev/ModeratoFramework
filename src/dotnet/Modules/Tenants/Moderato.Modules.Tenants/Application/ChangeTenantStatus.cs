using Moderato.Auditing.Abstractions;
using Moderato.Context;
using Moderato.Modules.Tenants.Contracts.Responses;
using Moderato.Modules.Tenants.Contracts;
using Moderato.Modules.Tenants.Domain;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Application;

internal sealed class ChangeTenantStatus(
    ITenantStore tenants,
    GetTenant reader,
    ICurrentUser user,
    IAuditScopeFactory audits,
    ISecurityEventRecorder? securityEvents = null
)
{
    public async Task<Result<TenantResponse, ChangeTenantStatusError>> SuspendAsync(
        TenantId tenantId,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.tenants.suspended");

        return await ChangeAsync(
            tenantId,
            tenant => tenant.Suspend(),
            SecurityEventKeys.TenantSuspended,
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result<TenantResponse, ChangeTenantStatusError>> ResumeAsync(
        TenantId tenantId,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.tenants.resumed");

        return await ChangeAsync(
            tenantId,
            tenant => tenant.Resume(),
            SecurityEventKeys.TenantResumed,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<TenantResponse, ChangeTenantStatusError>> ChangeAsync(
        TenantId tenantId,
        Action<Tenant> change,
        string securityEventKey,
        CancellationToken cancellationToken)
    {
        var tenant = await tenants.GetAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (tenant is null)
            return new TenantNotFoundError(tenantId);

        var before = tenant.Status;
        change(tenant);
        if (tenant.Status != before)
        {
            var saved = await tenants.SaveAsync(tenant, cancellationToken).ConfigureAwait(false);
            if (saved.IsFailure)
                return new ConcurrencyConflictError();

            await RecordAsync(tenantId, securityEventKey, cancellationToken).ConfigureAwait(false);
        }

        return await reader.RespondAsync(tenant, cancellationToken).ConfigureAwait(false);
    }

    // In the tenant itself, so its administrators see it too. Without the identity module nobody records it.
    private Task RecordAsync(TenantId tenantId, string key, CancellationToken cancellationToken) =>
        securityEvents?.RecordAsync(
            new SecurityEvent(key) { UserId = user.UserId, TenantId = tenantId.Value },
            cancellationToken) ?? Task.CompletedTask;
}
