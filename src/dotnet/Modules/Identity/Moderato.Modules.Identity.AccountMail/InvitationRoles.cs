using Microsoft.Extensions.DependencyInjection;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Results;

namespace Moderato.Modules.Identity.AccountMail;

// Nobody invites with rights they may not give: the checks of giving a role, plus the right to invite there.
internal sealed class InvitationRoles(
    AssignRole assign,
    RoleChoices choices,
    RoleCatalog catalog,
    KnownRoles known,
    ManagedRoles settings,
    UserReach reach,
    UserAdministration administration,
    IServiceProvider services
)
{
    public async Task<IReadOnlyList<AssignableRoleItem>> GetChoicesAsync(CancellationToken cancellationToken)
    {
        if (administration.CanManageRoles)
            return await choices.GetAsync([], cancellationToken);

        var items = new List<AssignableRoleItem>();
        foreach (var role in await catalog.GetAllAsync(cancellationToken))
        {
            if ((await CheckRoleAsync(role.Key, unitId: null, cancellationToken)).IsSuccess)
            {
                items.Add(new AssignableRoleItem
                {
                    Role = role.Key,
                    Name = role.Name,
                    IsAssignable = true,
                    IsAssignableToUnits = false,
                });
            }
        }

        return items;
    }

    public async Task<Result<InvitationError>> CheckAsync(
        IReadOnlyList<string> roles,
        Guid? unitId,
        CancellationToken cancellationToken)
    {
        if (known.HasRoleClaims && services.GetService<ITenantContext>()?.TenantId is not null)
            return (InvitationError)new LocalInvitationInTenantError();

        if (await reach.GetHeldAsync(IdentityPermissions.UsersInvite, cancellationToken) is { } units
            && (unitId is not { } unit || !units.Contains(unit)))
        {
            return (InvitationError)new PermissionsNotHeldError([IdentityPermissions.UsersInvite]);
        }

        if (unitId is not null && roles.Count == 0)
            return (InvitationError)new InvitationWithoutRoleError();

        if (roles.Count > settings.MaxRolesPerUser)
            return (InvitationError)new TooManyRolesError(settings.MaxRolesPerUser);

        foreach (var role in roles)
        {
            var allowed = await CheckRoleAsync(role, unitId, cancellationToken);
            if (allowed.IsFailure)
                return allowed;
        }

        return new Success();
    }

    private async Task<Result<InvitationError>> CheckRoleAsync(
        string role,
        Guid? unitId,
        CancellationToken cancellationToken)
    {
        if (unitId is not null && known.HasRoleClaims)
            return (InvitationError)new RoleLevelError(role);

        if (unitId is null && !catalog.IsHeld(IdentityPermissions.RoleAssignmentsAssign))
            return (InvitationError)new PermissionsNotHeldError([IdentityPermissions.RoleAssignmentsAssign]);

        var allowed = await assign.CheckAsync(role, unitId, cancellationToken);
        return allowed.IsFailure ? (InvitationError)allowed.Error : new Success();
    }
}
