using System.Security.Claims;

namespace Moderato.Context;

internal static class CurrentUserPrincipal
{
    public const string AuthenticationType = "Moderato.Context";

    // ModeratoClaimTypes.CurrentUserId in Moderato.Authorization reads the same claim.
    public const string UserIdClaimType = "moderato:user-id";

    public static ClaimsPrincipal Of(string? userId) => userId is null
        ? new ClaimsPrincipal(new ClaimsIdentity())
        : new ClaimsPrincipal(
            new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, userId), new Claim(UserIdClaimType, userId)],
                AuthenticationType));

    // On a copy: the edge's principal, and the session it is stored in, keeps only its own claims.
    public static ClaimsPrincipal Stamped(ClaimsPrincipal principal, string userId)
    {
        if (principal.HasClaim(UserIdClaimType, userId))
            return principal;

        var stamped = principal.Clone();
        stamped.AddIdentity(new ClaimsIdentity([new Claim(UserIdClaimType, userId)], AuthenticationType));
        return stamped;
    }
}
