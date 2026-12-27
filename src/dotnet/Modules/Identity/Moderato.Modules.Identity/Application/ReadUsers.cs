using Moderato.AspNetCore.Identity;
using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts.Queries;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Application;

internal sealed class ReadUsers(
    IUserStore users,
    UserReach reach,
    RoleCatalog catalog,
    UserAdministration administration
)
{
    public async Task<PagedResult<UserListItem>> SearchAsync(UsersQuery query, CancellationToken cancellationToken) =>
        await users.SearchAsync(
            query,
            await reach.GetAsync(IdentityPermissions.UsersRead, cancellationToken),
            cancellationToken);

    public async Task<UserAccessResponse> GetAccessAsync(CancellationToken cancellationToken)
    {
        var units = await reach.GetAsync(IdentityPermissions.UsersRead, cancellationToken);
        var canRead = units is null or { Count: > 0 };
        var roles = canRead ? await catalog.GetAllAsync(cancellationToken) : [];
        return new UserAccessResponse
        {
            CanRead = canRead,
            CanDisable = await CanAsync(IdentityPermissions.UsersDisable, cancellationToken),
            CanEnable = await CanAsync(IdentityPermissions.UsersEnable, cancellationToken),
            CanEdit = await CanAsync(IdentityPermissions.UsersEdit, cancellationToken),
            CanSetOneTimePassword = await CanAsync(IdentityPermissions.UsersSetOneTimePassword, cancellationToken),
            CanInvite = administration.CanInvite && await reach.GetHeldAsync(
                IdentityPermissions.UsersInvite,
                cancellationToken) is null or { Count: > 0 },
            CanResetTwoFactor = administration.CanResetTwoFactor
                && await CanAsync(IdentityPermissions.UsersResetTwoFactor, cancellationToken),
            CanRemoveLogins = administration.CanRemoveLogins
                && await CanAsync(IdentityPermissions.UsersRemoveLogin, cancellationToken),
            CanMerge = administration.CanMerge && await CanAsync(IdentityPermissions.UsersMerge, cancellationToken),
            CanReadRoles = await CanAsync(IdentityPermissions.RoleAssignmentsRead, cancellationToken),
            CanReadSessions = catalog.IsHeld(IdentityPermissions.SessionsRead),
            CanEndSessions = catalog.IsHeld(IdentityPermissions.SessionsEnd),
            Roles =
            [
                .. roles.Where(role => units is null || role.Levels.HasFlag(RoleLevels.Unit))
                    .Select(role => new RoleOption { Role = role.Key, Name = role.Name }),
            ],
        };
    }

    private async Task<bool> CanAsync(string permission, CancellationToken cancellationToken) =>
        await reach.GetAsync(permission, cancellationToken) is null or { Count: > 0 };
}
