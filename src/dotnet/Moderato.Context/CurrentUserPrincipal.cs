using System.Security.Claims;

namespace Moderato.Context;

internal static class CurrentUserPrincipal
{
    public const string AuthenticationType = "Moderato.Context";

    /// <summary>The claim with <see cref="ICurrentUser.UserId"/>; <c>ModeratoClaimTypes.CurrentUserId</c> in Moderato.Authorization reads it first.</summary>
    public const string UserIdClaimType = "moderato:user-id";

    public static ClaimsPrincipal Of(string? userId) => userId is null
        ? new ClaimsPrincipal(new ClaimsIdentity())
        : new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId), new Claim(UserIdClaimType, userId)], AuthenticationType));

    /// <summary>Adds an identity with the configured user ID to the edge's <paramref name="principal"/>, once.</summary>
    public static void Stamp(ClaimsPrincipal principal, string userId)
    {
        if (!principal.HasClaim(UserIdClaimType, userId))
            principal.AddIdentity(new ClaimsIdentity([new Claim(UserIdClaimType, userId)], AuthenticationType));
    }
}
