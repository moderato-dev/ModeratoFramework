using Moderato.Modules.Identity.Contracts.Responses;

namespace Moderato.Modules.Identity.Application;

internal static class UserPermissionsMappings
{
    public static IEnumerable<GivenRoleItem> InOrder(this IEnumerable<GivenRoleItem> roles) =>
        roles.OrderBy(role => role.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(role => role.UnitId is not null)
            .ThenBy(role => role.UnitName, StringComparer.OrdinalIgnoreCase);

    public static PermissionSourceItem ToSource(this GivenRoleItem role) => new()
    {
        Role = role.Role,
        RoleName = role.Name,
        UnitId = role.UnitId,
        UnitName = role.UnitName,
        IsExternal = role.IsExternal,
    };

    public static IReadOnlyList<UserPermissionItem> ToItems(
        this IEnumerable<(string Permission, PermissionSourceItem Source)> sources) =>
        [
            .. sources.GroupBy(source => source.Permission, source => source.Source, StringComparer.Ordinal)
                .OrderBy(permission => permission.Key, StringComparer.Ordinal)
                .Select(permission => new UserPermissionItem
                {
                    Permission = permission.Key,
                    Sources = [.. permission],
                }),
        ];
}
