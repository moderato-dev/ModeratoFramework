using System.Security.Claims;

namespace Moderato.Context;

internal static class CurrentUserPrincipal
{
    public const string AuthenticationType = "Moderato.Context";

    /// <summary>
    /// The claim with <see cref="ICurrentUser.UserId"/>; <c>ModeratoClaimTypes.CurrentUserId</c> in
    /// Moderato.Authorization reads it first.
    /// </summary>
    public const string UserIdClaimType = "moderato:user-id";

    public static ClaimsPrincipal Of(string? userId) => userId is null
        ? new ClaimsPrincipal(new ClaimsIdentity())
        : new ClaimsPrincipal(
            new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, userId), new Claim(UserIdClaimType, userId)],
                AuthenticationType));

    /// <summary>
    /// The edge's <paramref name="principal"/> with an identity holding the configured user ID added, on a copy: the
    /// edge's principal (and the session it is stored in) keeps only its own claims.
    /// </summary>
    public static ClaimsPrincipal Stamped(ClaimsPrincipal principal, string userId)
    {
        if (principal.HasClaim(UserIdClaimType, userId))
            return principal;

        var stamped = principal.Clone();
        stamped.AddIdentity(new ClaimsIdentity([new Claim(UserIdClaimType, userId)], AuthenticationType));
        return stamped;
    }
}
