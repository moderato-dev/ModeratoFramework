using System.Security.Claims;

namespace Moderato.AspNetCore.Identity;

// The token goes along with the principal of the sign-in, never into the session. Only the app sets it: a claim of the
// identity provider with this name is dropped.
internal static class InvitationClaim
{
    private const string Type = "moderato:invitation";

    public static void Set(ClaimsPrincipal signIn, string? token)
    {
        foreach (var identity in signIn.Identities)
        {
            foreach (var claim in identity.FindAll(Type).ToList())
                identity.RemoveClaim(claim);
        }

        if (token is not null)
            signIn.AddIdentity(new ClaimsIdentity([new Claim(Type, token)]));
    }

    public static string? Of(ClaimsPrincipal signIn) => signIn.FindFirst(Type)?.Value;
}
