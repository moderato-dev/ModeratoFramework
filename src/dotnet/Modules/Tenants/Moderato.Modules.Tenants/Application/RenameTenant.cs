using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Modules.Tenants.Contracts.Requests;
using Moderato.Modules.Tenants.Contracts.Responses;
using Moderato.Modules.Tenants.Contracts;
using Moderato.Modules.Tenants.Domain;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Application;

internal sealed record RenameTenantCommand(TenantId TenantId, RenameTenantRequest Request, long ExpectedVersion);

internal sealed class RenameTenant(
    ITenantStore tenants,
    GetTenant reader,
    OldSlugPolicy oldSlugs,
    TimeProvider time,
    IAuditScopeFactory audits
) : ICommandHandler<RenameTenantCommand, Result<TenantResponse, RenameTenantError>>
{
    public async Task<Result<TenantResponse, RenameTenantError>> HandleAsync(
        RenameTenantCommand command,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.tenants.renamed");

        if (!Tenant.IsValidName(command.Request.Name))
            return new InvalidTenantNameError();

        var tenant = await tenants.GetAsync(command.TenantId, cancellationToken).ConfigureAwait(false);
        if (tenant is null)
            return new TenantNotFoundError(command.TenantId);

        if (tenant.Version != command.ExpectedVersion)
            return new StaleVersionError(command.ExpectedVersion, tenant.Version);

        var oldSlug = tenant.Slug;
        tenant.Rename(command.Request.Slug, command.Request.Name);
        if (command.Request.Slug != oldSlug)
        {
            if (!await TryClaimAsync(tenant, cancellationToken).ConfigureAwait(false))
                return new TenantSlugTakenError(command.Request.Slug);

            await RetireAsync(oldSlug, cancellationToken).ConfigureAwait(false);
        }

        var saved = await tenants.SaveAsync(tenant, cancellationToken).ConfigureAwait(false);
        if (saved.IsFailure)
            return saved.Failure;

        return await reader.RespondAsync(tenant, cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> TryClaimAsync(Tenant tenant, CancellationToken cancellationToken)
    {
        var claim = await tenants.GetClaimAsync(tenant.Slug, cancellationToken).ConfigureAwait(false);
        if (claim is null)
        {
            tenants.Add(SlugClaim.Of(tenant));
            return true;
        }

        if (!claim.CanBeTakenBy(tenant.Id, time.GetUtcNow()))
            return false;

        claim.Take(tenant.Id);
        return true;
    }

    private async Task RetireAsync(TenantSlug oldSlug, CancellationToken cancellationToken)
    {
        if (await tenants.GetClaimAsync(oldSlug, cancellationToken).ConfigureAwait(false) is not { } claim)
            return;

        if (oldSlugs.IsKept)
            claim.Retire(time.GetUtcNow() + oldSlugs.FreeAfter);
        else
            tenants.Remove(claim);
    }
}
