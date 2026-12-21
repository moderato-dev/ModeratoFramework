using System.Security.Claims;

namespace Moderato.Authorization;

/// <summary>What an authorization handler reads from the principal: its permissions and its user ID.</summary>
public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// Whether the signed-in <paramref name="user"/> holds <paramref name="permission"/> (a claim of
    /// <paramref name="claimType"/>).
    /// </summary>
    /// <param name="user">The principal, e.g. <c>AuthorizationHandlerContext.User</c>.</param>
    /// <param name="permission">The permission, e.g. <c>BankingPermissions.AccountsRead</c>.</param>
    /// <param name="claimType">The permission claim type; pass <c>PermissionOptions.ClaimType</c> when the app changed
    /// it.</param>
    /// <returns><see langword="false"/> for an anonymous principal.</returns>
    public static bool HasPermission(
        this ClaimsPrincipal user,
        string permission,
        string claimType = ModeratoClaimTypes.Permission)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentException.ThrowIfNullOrWhiteSpace(permission);
        ArgumentException.ThrowIfNullOrWhiteSpace(claimType);
        return user.Identities.Any(identity => identity.IsAuthenticated && identity.HasClaim(claimType, permission));
    }

    /// <summary>
    /// The user ID of the signed-in <paramref name="user"/>: <see cref="ModeratoClaimTypes.CurrentUserId"/> (the
    /// configured user ID of <c>ICurrentUser.Principal</c>), else <see cref="ModeratoClaimTypes.UserId"/>, first match.
    /// </summary>
    /// <param name="user">The principal.</param>
    /// <returns>The user ID, or <see langword="null"/> when anonymous.</returns>
    public static string? FindUserId(this ClaimsPrincipal user)
    {
        ArgumentNullException.ThrowIfNull(user);
        var identities = user.Identities.Where(identity => identity.IsAuthenticated).ToList();
        return ModeratoClaimTypes.UserId.Prepend(ModeratoClaimTypes.CurrentUserId)
            .Select(
                type => identities.Select(identity => identity.FindFirst(type)?.Value).FirstOrDefault(
                    id => !string.IsNullOrWhiteSpace(id)))
            .FirstOrDefault(id => id is not null);
    }
}
