using System.Security.Claims;

namespace Moderato.Authorization;

/// <summary>The claim types the framework reads by default.</summary>
public static class ModeratoClaimTypes
{
    /// <summary>One claim per permission (ADR-0039); the default of <c>PermissionOptions.ClaimType</c>.</summary>
    public const string Permission = "permission";

    /// <summary>
    /// The user ID of <c>ICurrentUser</c> (Moderato.Context adds it to the principal, from
    /// <c>CurrentUserOptions.UserIdClaimTypes</c>): read first, so an owner rule sees the same ID over HTTP, in a
    /// message and in a job.
    /// </summary>
    public const string CurrentUserId = "moderato:user-id";

    /// <summary>
    /// The user ID claims, first match wins: <see cref="ClaimTypes.NameIdentifier"/>, then <c>sub</c>; the default of
    /// <c>CurrentUserOptions.UserIdClaimTypes</c>.
    /// </summary>
    public static IReadOnlyList<string> UserId { get; } = [ClaimTypes.NameIdentifier, "sub"];
}
