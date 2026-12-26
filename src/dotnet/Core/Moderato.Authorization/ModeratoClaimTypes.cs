using System.Security.Claims;

namespace Moderato.Authorization;

/// <summary>The claim types the framework reads by default.</summary>
public static class ModeratoClaimTypes
{
    /// <summary>One claim per permission (ADR-0039); the default of <c>PermissionOptions.ClaimType</c>.</summary>
    public const string Permission = "permission";

    /// <summary>
    /// The user ID of <c>ICurrentUser</c> (Moderato.Context adds it to the principal, from
    /// <c>CurrentUserOptions.UserIdClaimTypes</c>): read first, so an owner rule sees the ID the app chose.
    /// </summary>
    public const string CurrentUserId = "moderato:user-id";

    /// <summary>What the calling application may do at most, whatever the user may do: permissions, separated by
    /// spaces. Only on the principal of an access token; without the claim there is no limit.</summary>
    public const string PermissionLimit = "moderato:permission-limit";

    /// <summary>
    /// The user ID claims, first match wins: <see cref="ClaimTypes.NameIdentifier"/>, then <c>sub</c>; the default of
    /// <c>CurrentUserOptions.UserIdClaimTypes</c>.
    /// </summary>
    public static IReadOnlyList<string> UserId { get; } = [ClaimTypes.NameIdentifier, "sub"];
}
