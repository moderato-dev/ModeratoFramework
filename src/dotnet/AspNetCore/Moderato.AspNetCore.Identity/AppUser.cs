namespace Moderato.AspNetCore.Identity;

/// <summary>The person in the app (ADR-0036): owns the roles and 0..n logins. Other modules key on <see cref="Id"/>,
/// never on this record.</summary>
/// <param name="Id">The app user id.</param>
/// <param name="DisplayName">The name shown in the app; the provider's, or the user's own.</param>
public sealed record AppUser(AppUserId Id, string DisplayName)
{
    /// <summary>A disabled app user cannot sign in. The identity module ends every session at once; with another store
    /// the session ends at the next role refresh.</summary>
    public bool IsEnabled { get; init; } = true;

    /// <summary>
    /// The app user's roles: managed in the app (database role source) or copied from the role source at each sign-in.
    /// </summary>
    public IReadOnlyList<string> Roles { get; init; } = [];

    /// <summary>The roles the app user has on units only. They count for the sign-in requirements; what
    /// they allow is asked on the unit.</summary>
    public IReadOnlyList<string> UnitRoles { get; init; } = [];
}
