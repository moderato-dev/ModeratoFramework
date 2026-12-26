using System.Security.Claims;

namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>Where the request's user ID comes from.</summary>
public sealed class CurrentUserOptions
{
    /// <summary>
    /// Claim types tried in order; the first the principal has is the user ID. Default
    /// <see cref="ClaimTypes.NameIdentifier"/> (JWT <c>sub</c> after the default claim mapping), then <c>sub</c>. Entra
    /// ID object ID: add <c>oid</c> first.
    /// </summary>
    public IList<string> UserIdClaimTypes { get; } = [ClaimTypes.NameIdentifier, "sub"];
}
