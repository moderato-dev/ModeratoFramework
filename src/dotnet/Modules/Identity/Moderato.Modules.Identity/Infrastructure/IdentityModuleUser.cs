using Microsoft.AspNetCore.Identity;
using Moderato.AspNetCore.Identity;

namespace Moderato.Modules.Identity.Infrastructure;

/// <summary>An app user as ASP.NET Core Identity stores it, for every sign-in scheme (ADR-0062). Its <c>Id</c> is the
/// app user id (<see cref="AppUserId"/>, the session's <c>sub</c>). Manage local accounts with
/// <c>UserManager&lt;IdentityModuleUser&gt;</c>.</summary>
public class IdentityModuleUser : IdentityUser<Guid>
{
    /// <summary>A user with a new id.</summary>
    public IdentityModuleUser()
    {
        Id = AppUserId.New(TimeProvider.System).Value;
        SecurityStamp = Guid.NewGuid().ToString();
    }

    /// <summary>A local account with a new id; its display name is the user name until the app sets another.</summary>
    /// <param name="userName">The name the person signs in with.</param>
    public IdentityModuleUser(string userName)
        : this()
    {
        UserName = userName;
        DisplayName = userName;
    }

    /// <summary>The name shown in the app.</summary>
    public string DisplayName { get; set; } = "";

    /// <summary>A disabled user cannot sign in, and loses the session at the next role refresh.</summary>
    public bool IsEnabled { get; set; } = true;
}
