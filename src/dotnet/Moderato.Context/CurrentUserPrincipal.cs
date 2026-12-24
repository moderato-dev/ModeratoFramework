using System.Security.Claims;

namespace Moderato.Context;

internal static class CurrentUserPrincipal
{
    public const string AuthenticationType = "Moderato.Context";

    // ModeratoClaimTypes.CurrentUserId in Moderato.Authorization reads the same claim.
    public const string UserIdClaimType = "moderato:user-id";

    private const string SystemActorClaimType = "moderato:system-actor";

    // Only an identity made here has it: a token or cookie cannot claim to be the system.
    private const string SystemAuthenticationType = "Moderato.System";

    public static ClaimsPrincipal OfSystem(string actor) =>
        new(new ClaimsIdentity([new Claim(SystemActorClaimType, actor)], SystemAuthenticationType));

    public static string? FindSystemActor(ClaimsPrincipal principal) =>
        principal.Identities.FirstOrDefault(identity => identity.AuthenticationType == SystemAuthenticationType)
            ?.FindFirst(SystemActorClaimType)?.Value;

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
