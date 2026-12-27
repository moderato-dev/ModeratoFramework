using Moderato.AspNetCore.Identity;
using Moderato.Modules.Identity.Contracts.Responses;

namespace Moderato.Modules.Identity.Application;

internal static class RoleMappings
{
    public static RoleResponse ToResponse(this RoleEntry role, RoleLevels level, int users) => new()
    {
        Role = role.Key,
        Name = role.Name,
        Description = role.Stored?.Description,
        Permissions = role.Permissions,
        IsStatic = role.IsStatic,
        IsDisabled = role.IsDisabled,
        IsDefault = role.Stored is { IsDefault: true },
        IsAssignable = role.Levels.HasFlag(level),
        IsAssignableToUnits = role.Levels.HasFlag(RoleLevels.Unit),
        IsInherited = role.IsInherited,
        Users = users,
        Version = role.Stored?.Version ?? 0,
    };

    public static UserRolesResponse ToResponse(
        this IEnumerable<(string Role, Guid? UnitId)> roles,
        IReadOnlyDictionary<string, string> names) => new()
        {
            Roles =
            [
                .. roles.OrderBy(role => role.Role, StringComparer.Ordinal).ThenBy(role => role.UnitId).Select(
                    role => new UserRoleItem
                    {
                        Role = role.Role,
                        Name = names.GetValueOrDefault(role.Role, role.Role),
                        UnitId = role.UnitId,
                    }),
            ],
        };
}
