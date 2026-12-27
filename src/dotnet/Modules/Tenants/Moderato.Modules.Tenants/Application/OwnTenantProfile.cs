using Moderato.Auditing.Abstractions;
using Moderato.Modules.Tenants.Contracts.Requests;
using Moderato.Modules.Tenants.Contracts.Responses;
using Moderato.Modules.Tenants.Contracts;
using Moderato.Modules.Tenants.Domain;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Application;

// The profile of the tenant the request works in: an admin of a tenant reaches no other.
internal sealed class OwnTenantProfile(
    ITenantStore tenants,
    ITenantContext context,
    IAuditScopeFactory audits
)
{
    public async Task<Result<TenantProfileResponse, TenantNotFoundError>> GetAsync(
        CancellationToken cancellationToken)
    {
        var tenantId = context.RequiredTenantId;
        return await tenants.GetAsync(tenantId, cancellationToken).ConfigureAwait(false) is { } tenant
            ? tenant.ToProfile()
            : new TenantNotFoundError(tenantId);
    }

    public async Task<Result<TenantProfileResponse, ChangeTenantProfileError>> ChangeAsync(
        ChangeTenantProfileRequest request,
        long expectedVersion,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.tenants.profile-changed");

        if (!Tenant.IsValidName(request.Name))
            return new InvalidTenantNameError();

        if (!Tenant.IsValidContactEmail(request.ContactEmail))
            return new InvalidTenantContactError();

        var tenantId = context.RequiredTenantId;
        var tenant = await tenants.GetAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (tenant is null)
            return new TenantNotFoundError(tenantId);

        if (tenant.Version != expectedVersion)
            return new StaleVersionError(expectedVersion, tenant.Version);

        tenant.ChangeProfile(request.Name, request.ContactName, request.ContactEmail);
        var saved = await tenants.SaveAsync(tenant, cancellationToken).ConfigureAwait(false);
        // The slug does not change here, so only a concurrent change can fail the save.
        if (saved.IsFailure)
            return new ConcurrencyConflictError();

        return tenant.ToProfile();
    }
}
