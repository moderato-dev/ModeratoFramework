using Moderato.AspNetCore.Identity;

namespace Moderato.Modules.Identity.Application;

internal sealed record ManagedRoles
{
    public RoleLevels OwnRoleLevels { get; init; }

    public string? TenantAdminRole { get; init; }

    public int MaxRolesPerUser { get; init; } = 500;

    public bool HasOwnRoles => OwnRoleLevels != RoleLevels.None;
}
