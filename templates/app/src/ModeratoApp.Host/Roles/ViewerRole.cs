using Moderato.AspNetCore.Identity;

namespace ModeratoApp.Host.Roles;

// The role of everyone who signs in (DefaultRoles in appsettings.json).
public sealed class ViewerRole : IStaticRole
{
    public static string Name => "viewer";

    public static RoleLevels Levels => RoleLevels.Tenant;

    public static IEnumerable<string> Permissions => [];
}
