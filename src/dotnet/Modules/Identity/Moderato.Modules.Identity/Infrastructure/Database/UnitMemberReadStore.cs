using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Responses;

namespace Moderato.Modules.Identity.Infrastructure.Database;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class UnitMemberReadStore(
    IdentityModuleDbContext db
) : IUnitMemberReadStore
{
    public async Task<PagedResult<UnitMemberItem>> ListAsync(
        Guid unitId,
        IReadOnlyList<Guid> above,
        IReadOnlyList<RoleEntry> roles,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        var names = roles.ToDictionary(role => role.Key, role => role.Name, StringComparer.Ordinal);
        var thisLevelOnly = roles.Where(role => !role.IsInherited).Select(role => role.Key).ToList();
        var onUnit = db.AppUserRoles.AsNoTracking().Where(row => row.UnitId == unitId
            || (above.Contains(row.UnitId!.Value) && !thisLevelOnly.Contains(row.Role)));

        var members = await db.Users.AsNoTracking()
            .Where(user => onUnit.Any(row => row.UserId == user.Id))
            .OrderBy(user => user.DisplayName)
            .ThenBy(user => user.Id)
            .ToPagedResultAsync(
                page,
                user => new { user.Id, user.DisplayName, user.Email },
                cancellationToken);
        var ids = members.Items.Select(user => user.Id).ToList();
        var given = (await onUnit.Where(row => ids.Contains(row.UserId))
                .Select(row => new { row.UserId, row.Role, row.UnitId })
                .ToListAsync(cancellationToken))
            .ToLookup(row => row.UserId, row => (row.Role, row.UnitId));
        return PagedResult.Create<UnitMemberItem>(
            [
                .. members.Items.Select(user => new UnitMemberItem
                {
                    UserId = user.Id,
                    DisplayName = user.DisplayName,
                    Email = user.Email,
                    Roles = given[user.Id].ToResponse(names).Roles,
                }),
            ],
            page,
            members.TotalItems);
    }
}
