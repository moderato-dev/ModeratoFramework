using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal sealed class ReadRoles(
    RoleCatalog catalog,
    IRoleStore roles,
    ManagedRoles settings,
    IOptions<PermissionOptions> permissions
)
{
    public async Task<RoleListResponse> ListAsync(CancellationToken cancellationToken)
    {
        var entries = await catalog.GetAllAsync(cancellationToken);
        var users = await roles.CountUsersAsync(cancellationToken);
        return new RoleListResponse
        {
            HasOwnRoles = settings.HasOwnRoles,
            Roles = [.. entries.Select(role => role.ToResponse(catalog.Level, users.GetValueOrDefault(role.Key)))],
        };
    }

    public async Task<Result<RoleResponse, RoleNotFoundError>> GetAsync(string key, CancellationToken cancellationToken)
    {
        if (await catalog.FindAsync(key, cancellationToken) is not { } role)
            return new RoleNotFoundError(key);

        var users = await roles.CountUsersAsync(cancellationToken);
        return role.ToResponse(catalog.Level, users.GetValueOrDefault(key));
    }

    public PermissionListResponse ListPermissions() => new()
    {
        Permissions =
        [
            .. permissions.Value.Permissions.Order(StringComparer.Ordinal).Select(
                permission => new PermissionItem { Permission = permission, IsHeld = catalog.IsHeld(permission) }),
        ],
    };

    public async Task<Result<DefaultRolePreviewResponse, RoleNotFoundError>> PreviewDefaultAsync(
        string key,
        CancellationToken cancellationToken) =>
        await catalog.FindAsync(key, cancellationToken) is null
            ? new RoleNotFoundError(key)
            : new DefaultRolePreviewResponse { Users = await roles.CountUsersWithoutAsync(key, cancellationToken) };
}
