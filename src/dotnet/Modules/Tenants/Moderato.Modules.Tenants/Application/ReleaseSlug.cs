using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Modules.Tenants.Contracts;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Application;

internal sealed record ReleaseSlugCommand(TenantSlug Slug);

internal sealed class ReleaseSlug(
    ITenantStore tenants,
    IAuditScopeFactory audits
) : ICommandHandler<ReleaseSlugCommand, Result<ReleaseSlugError>>
{
    public async Task<Result<ReleaseSlugError>> HandleAsync(
        ReleaseSlugCommand command,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.tenants.slug-released");

        var claim = await tenants.GetClaimAsync(command.Slug, cancellationToken).ConfigureAwait(false);
        if (claim is null || await tenants.GetAsync(
            claim.TenantId,
            cancellationToken).ConfigureAwait(false) is not { } tenant)
        {
            return new TenantSlugNotFoundError(command.Slug);
        }

        if (tenant.Slug == command.Slug)
            return new TenantSlugInUseError(command.Slug);

        tenants.Remove(claim);
        // Saved with the tenant: its version stops a rename back to this slug at the same moment.
        var saved = await tenants.SaveAsync(tenant, cancellationToken).ConfigureAwait(false);
        return saved.IsFailure ? new ConcurrencyConflictError() : new Success();
    }
}
