using System.Security.Claims;
using Moderato.AspNetCore.Identity;
using Moderato.Modules.Identity.Contracts;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal sealed class TenantAdmins(
    IRoleAssignmentStore assignments,
    INamedAdminStore named,
    ManagedRoles settings,
    ITenantContext tenant
) : ITenantAdmins,
    IFirstTenantAdmin
{
    public async Task<Result<AddTenantAdminError>> AddAsync(Guid appUserId, CancellationToken cancellationToken)
    {
        _ = tenant.RequiredTenantId;
        var saved = await assignments.AssignAsync(
            appUserId,
            settings.TenantAdminRole!,
            unitId: null,
            cancellationToken);
        return saved.IsSuccess ? new Success() : saved.Error switch
        {
            UserNotFoundError e => (AddTenantAdminError)e,
            TooManyRolesError e => (AddTenantAdminError)e,
            LastTenantAdminError => throw new InvalidOperationException("Adding a tenant admin takes none away."),
        };
    }

    public async Task<Result<InvalidAdminEmailError>> NameFirstAsync(string email, CancellationToken cancellationToken)
    {
        _ = tenant.RequiredTenantId;
        if (!EmailAddress.TryParse(email, out var address))
            return new InvalidAdminEmailError();

        await named.SaveAsync(address, cancellationToken);
        return new Success();
    }

    public async ValueTask<bool> IsNamedAsync(ClaimsPrincipal signIn, CancellationToken ct) =>
        tenant.TenantId is not null
        && ProviderProfile.Of(signIn) is { IsEmailVerified: true, Email: { } email }
        && await named.FindEmailAsync(ct) is { } address
        && EmailAddress.IsSame(address, email);

    public async ValueTask ClaimAsync(AppUserId user, CancellationToken ct)
    {
        var added = await AddAsync(user.Value, ct);
        if (added.IsFailure)
            throw new InvalidOperationException($"The named tenant admin did not get the role: {added.Error}");
    }
}
