using Microsoft.AspNetCore.Identity;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Identity;

namespace Moderato.Modules.Identity.Infrastructure;

/// <summary>An app user as ASP.NET Core Identity stores it, for every sign-in scheme (ADR-0062). Its <c>Id</c> is the
/// app user id (<see cref="AppUserId"/>, the session's <c>sub</c>). Manage local accounts with
/// <c>UserManager&lt;IdentityModuleUser&gt;</c>.</summary>
public class IdentityModuleUser : IdentityUser<Guid>, IOneTimePasswordAccount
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

    /// <summary>The name comes from the identity provider and follows it at every sign-in: read-only in the
    /// app.</summary>
    public bool IsNameFromProvider { get; internal set; }

    /// <summary>The e-mail address comes from the identity provider and follows it at every sign-in: read-only in the
    /// app.</summary>
    public bool IsEmailFromProvider { get; internal set; }

    /// <summary>A disabled user cannot sign in, and every session ends at once.</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>The user that this one became one with: it is retired and its id is never used again.
    /// <see langword="null"/>: not merged.</summary>
    public Guid? MergedIntoId { get; internal set; }

    /// <summary>The last sign-in with any scheme; <see langword="null"/>: never. Kept by the module.</summary>
    public DateTimeOffset? LastSignInAt { get; set; }

    /// <summary>When the roles were last taken over from outside the app (roles from claims, an own role source), a
    /// minute exact; <see langword="null"/>: never. Kept by the module.</summary>
    public DateTimeOffset? RolesSyncedAt { get; set; }

    /// <summary>The password is a one-time password: the sign-in asks for an own one before there is a session. Set it
    /// for a user the app adds with a password it chose.</summary>
    public bool HasOneTimePassword { get; set; }
}
