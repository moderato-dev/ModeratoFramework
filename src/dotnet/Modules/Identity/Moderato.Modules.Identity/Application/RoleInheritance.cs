using Moderato.AspNetCore.Identity;

namespace Moderato.Modules.Identity.Application;

// ADR-0061: a role counts for the units below, unless the code says "this level only".
internal sealed class RoleInheritance(
    IStaticRoles staticRoles,
    ManagedRoles settings
)
{
    // A role that no longer exists in code grants nothing; for who may take it away it counts below.
    public bool IsInherited(string role)
    {
        if (staticRoles.All.FirstOrDefault(known => known.Name == role) is { } known)
            return !known.Levels.HasFlag(RoleLevels.ThisLevelOnly);

        return !Guid.TryParse(role, out _) || !settings.OwnRoleLevels.HasFlag(RoleLevels.ThisLevelOnly);
    }
}
