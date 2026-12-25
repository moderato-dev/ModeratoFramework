using Moderato.Modules.Tenants.Contracts;
using Moderato.Modules.Tenants.Domain;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Application;

// The profile of the tenant the request works in: an admin of a tenant reaches no other.
internal sealed class OwnTenantProfile(
    ITenantStore tenants,
    ITenantContext context
)
{
    public async Task<Result<TenantProfileResponse, OwnTenantProfileError>> GetAsync(
        CancellationToken cancellationToken)
    {
        if (context.TenantId is not { } tenantId)
            return (OwnTenantProfileError)new NoOwnTenantError();

        return await tenants.GetAsync(tenantId, cancellationToken).ConfigureAwait(false) is { } tenant
            ? tenant.ToProfile()
            : (OwnTenantProfileError)new TenantNotFoundError(tenantId);
    }

    public async Task<Result<TenantProfileResponse, ChangeTenantProfileError>> ChangeAsync(
        ChangeTenantProfileRequest request,
        long expectedVersion,
        CancellationToken cancellationToken)
    {
        if (!Tenant.IsValidName(request.Name))
            return (ChangeTenantProfileError)new InvalidTenantNameError();

        if (!Tenant.IsValidContactEmail(request.ContactEmail))
            return (ChangeTenantProfileError)new InvalidTenantContactError();

        if (context.TenantId is not { } tenantId)
            return (ChangeTenantProfileError)new NoOwnTenantError();

        var tenant = await tenants.GetAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (tenant is null)
            return (ChangeTenantProfileError)new TenantNotFoundError(tenantId);

        if (tenant.Version != expectedVersion)
            return (ChangeTenantProfileError)new StaleVersionError(expectedVersion, tenant.Version);

        tenant.ChangeProfile(request.Name, request.ContactName, request.ContactEmail);
        var saved = await tenants.SaveAsync(tenant, cancellationToken).ConfigureAwait(false);
        if (saved.IsFailure)
            return (ChangeTenantProfileError)saved.Error;

        return tenant.ToProfile();
    }
}
