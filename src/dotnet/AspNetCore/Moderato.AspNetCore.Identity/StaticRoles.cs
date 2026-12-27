using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Identity;

/// <summary>On which levels a role can be given to a user (ADR-0061).</summary>
[Flags]
public enum RoleLevels
{
    /// <summary>No level chosen: the role cannot be assigned in the app.</summary>
    None = 0,

    /// <summary>The whole app: every user of an app without tenants, the platform users of one with tenants.</summary>
    App = 1,

    /// <summary>One tenant.</summary>
    Tenant = 2,

    /// <summary>One unit.</summary>
    Unit = 4,

    /// <summary>Together with a level: the role counts on the level it is given on, not for the units below. Without
    /// it a role also counts for every unit below.</summary>
    ThisLevelOnly = 8,
}

/// <summary>A role the app declares in code (<c>AddRole</c>) or configuration (<c>RolePermissions</c>).</summary>
/// <param name="Name">The role.</param>
/// <param name="Levels">Where it can be assigned.</param>
/// <param name="Permissions">Its permissions, sorted.</param>
public sealed record StaticRole(string Name, RoleLevels Levels, IReadOnlyList<string> Permissions);

/// <summary>The static roles of the app, from code and configuration together.</summary>
public interface IStaticRoles
{
    /// <summary>Every static role, by name.</summary>
    IReadOnlyList<StaticRole> All { get; }
}

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection, authentication or System.Text.Json.")]
internal sealed class StaticRoles(
    IEnumerable<CodeRoleProvider> code,
    IOptionsMonitor<ModeratoIdentityOptions> options
) : IStaticRoles
{
    public IReadOnlyList<StaticRole> All
    {
        get
        {
            var configured = options.CurrentValue.RolePermissions.Select(
                role => new StaticRole(role.Key, RoleLevels.None, [.. role.Value]));
            return
            [
                .. code.SelectMany(provider => provider.Roles)
                    .Concat(configured)
                    .GroupBy(role => role.Name, StringComparer.Ordinal)
                    .Select(role => new StaticRole(
                        role.Key,
                        role.Aggregate(RoleLevels.None, (levels, part) => levels | part.Levels),
                        [.. role.SelectMany(part => part.Permissions).Distinct().Order(StringComparer.Ordinal)]))
                    .OrderBy(role => role.Name, StringComparer.Ordinal),
            ];
        }
    }
}
