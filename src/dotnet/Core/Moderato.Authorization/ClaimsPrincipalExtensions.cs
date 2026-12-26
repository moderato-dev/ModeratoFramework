using System.Security.Claims;
using Moderato.Context;

namespace Moderato.Authorization;

/// <summary>What an authorization handler reads from the principal: its permissions and its user ID.</summary>
public static class ClaimsPrincipalExtensions
{
    // Managing tenants is work of the platform, not of a tenant (ADR-0068).
    private const string TenantManagement = "tenants.";

    /// <summary>Whether the signed-in <paramref name="user"/> holds <paramref name="permission"/> (a claim of
    /// <paramref name="claimType"/>). A system actor holds every permission, except to manage tenants
    /// (<c>tenants.…</c>).</summary>
    /// <returns><see langword="false"/> for an anonymous principal.</returns>
    public static bool HasPermission(
        this ClaimsPrincipal user,
        string permission,
        string claimType = ModeratoClaimTypes.Permission)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentException.ThrowIfNullOrWhiteSpace(permission);
        ArgumentException.ThrowIfNullOrWhiteSpace(claimType);
        if (SystemActors.Find(user) is not null)
            return !permission.StartsWith(TenantManagement, StringComparison.Ordinal);

        return user.Identities.Any(identity => identity.IsAuthenticated && identity.HasClaim(claimType, permission));
    }

    /// <summary>Whether the calling application may use <paramref name="permission"/> at all
    /// (<see cref="ModeratoClaimTypes.PermissionLimit"/>); always without a limit. For code that reads the rights of
    /// the user from somewhere else than this principal: those rights count only within the limit.</summary>
    public static bool IsWithinPermissionLimit(this ClaimsPrincipal user, string permission)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentException.ThrowIfNullOrWhiteSpace(permission);
        return user.FindAll(ModeratoClaimTypes.PermissionLimit)
            .All(limit => limit.Value.Split(' ').Contains(permission, StringComparer.Ordinal));
    }

    /// <summary>The user ID of the signed-in <paramref name="user"/>: <see cref="ModeratoClaimTypes.CurrentUserId"/>
    /// (the configured user ID of <c>ICurrentUser.Principal</c>), else <see cref="ModeratoClaimTypes.UserId"/>, first
    /// match.</summary>
    /// <param name="user">The principal.</param>
    /// <returns>The user ID, or <see langword="null"/> when anonymous or a system actor.</returns>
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
