using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Modules.Identity.Infrastructure;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class AccessResolver(
    ICurrentUser currentUser,
    IdentityModuleDbContext db,
    IRolePermissions permissions,
    RoleInheritance inheritance,
    IOptions<PermissionOptions> declared,
    IServiceProvider services
) : IAccessResolver
{
    private UserAccess? _access;

    public async ValueTask<UserAccess> GetAsync(CancellationToken cancellationToken) =>
        _access ??= await LoadAsync(cancellationToken);

    private async Task<UserAccess> LoadAsync(CancellationToken ct)
    {
        if (currentUser.SystemActor is not null)
        {
            var held = declared.Value.Permissions.Where(
                permission => currentUser.Principal.HasPermission(permission));
            return new UserAccess([new RoleGrant([.. held], UnitId: null)], await UnitsAsync(ct));
        }

        if (!Guid.TryParse(currentUser.UserId, out var id))
            return new UserAccess([], UnitTree.Empty);

        var rows = await db.AppUserRoles.AsNoTracking()
            .Where(row => row.UserId == id && db.Users.Any(user => user.Id == id && user.IsEnabled))
            .Select(row => new { row.UnitId, row.Role })
            .ToListAsync(ct);
        var grants = new List<RoleGrant>();
        foreach (var role in rows.GroupBy(row => row.Role, StringComparer.Ordinal))
        {
            // An application with an access token never gets more than its own permissions.
            string[] given = [.. (await permissions.GetAsync([role.Key], ct))
                .Where(permission => currentUser.Principal.IsWithinPermissionLimit(permission))];
            var isInherited = inheritance.IsInherited(role.Key);
            grants.AddRange(role.Select(row => new RoleGrant(
                given,
                row.UnitId is { } unitId ? UnitId.From(unitId) : null,
                isInherited)));
        }

        return new UserAccess(grants, await UnitsAsync(ct));
    }

    // An app without units has no tree; its roles are all for the whole tenant or app.
    private async ValueTask<UnitTree> UnitsAsync(CancellationToken ct) =>
        services.GetService<IUnitTree>() is { } units ? await units.GetAsync(ct) : UnitTree.Empty;
}

// The lists over units of every module ask the roles in the database.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class RolesUnitAccess(
    IAccessResolver access
) : IUnitAccess
{
    public async ValueTask<VisibleUnits> GetAsync(string permission, CancellationToken cancellationToken) =>
        (await access.GetAsync(cancellationToken)).UnitsWith(permission);
}
