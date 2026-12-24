using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Infrastructure;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class AccessResolver(
    ICurrentUser currentUser,
    IdentityModuleDbContext db,
    IRolePermissions permissions,
    IOptions<PermissionOptions> declared
) : IAccessResolver
{
    private UserAccess? _access;

    public async ValueTask<UserAccess> GetAsync(CancellationToken cancellationToken) =>
        _access ??= await LoadAsync(cancellationToken);

    private async Task<UserAccess> LoadAsync(CancellationToken ct)
    {
        if (currentUser.SystemActor is not null)
            return new UserAccess(
                declared.Value.Permissions.Where(permission => currentUser.Principal.HasPermission(permission)),
                new Dictionary<Guid, IReadOnlyList<string>>());

        if (!Guid.TryParse(currentUser.UserId, out var id))
            return new UserAccess([], new Dictionary<Guid, IReadOnlyList<string>>());

        var rows = await db.AppUserRoles.AsNoTracking()
            .Where(row => row.UserId == id && db.Users.Any(user => user.Id == id && user.IsEnabled))
            .Select(row => new { row.UnitId, row.Role })
            .ToListAsync(ct);
        var units = new Dictionary<Guid, IReadOnlyList<string>>();
        foreach (var unit in rows.Where(row => row.UnitId is not null).GroupBy(row => row.UnitId!.Value))
            units[unit.Key] = await permissions.GetAsync(unit.Select(row => row.Role), ct);

        var everywhere = rows.Where(row => row.UnitId is null).Select(row => row.Role);
        return new UserAccess(await permissions.GetAsync(everywhere, ct), units);
    }
}
