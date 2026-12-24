using Moderato.Context;
using Moderato.Modules.Tenants.Contracts;
using Moderato.Modules.Tenants.Domain;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Application;

internal sealed class CreateTenant(
    ITenantStore tenants,
    TimeProvider time,
    ICurrentUser user
) : ITenants
{
    public async Task<Result<TenantResponse, CreateTenantError>> CreateAsync(
        NewTenant tenant,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        if (user.SystemActor is { } actor)
        {
            throw new InvalidOperationException(
                $"'{actor}' has rights within its tenant only and cannot create one (ADR-0068): create it in the "
                + "request of the user.");
        }

        if (!Tenant.IsValidName(tenant.Name))
            return (CreateTenantError)new InvalidTenantNameError();

        if (tenant.Id is { } id && await tenants.GetAsync(id, cancellationToken).ConfigureAwait(false) is not null)
            return (CreateTenantError)new TenantExistsError(id);

        var now = time.GetUtcNow();
        var created = Tenant.Create(tenant.Id ?? TenantId.New(time), tenant.Slug, tenant.Name);
        var claim = await tenants.GetClaimAsync(tenant.Slug, cancellationToken).ConfigureAwait(false);
        if (claim is null)
            tenants.Add(SlugClaim.Of(created));
        else if (claim.CanBeTakenBy(created.Id, now))
            claim.Take(created.Id);
        else
            return (CreateTenantError)new TenantSlugTakenError(tenant.Slug);

        var saved = await tenants.SaveAsync(created, cancellationToken).ConfigureAwait(false);
        // A new tenant can only clash over its slug.
        if (saved.IsFailure)
            return (CreateTenantError)new TenantSlugTakenError(tenant.Slug);

        return created.ToResponse([], now);
    }
}
