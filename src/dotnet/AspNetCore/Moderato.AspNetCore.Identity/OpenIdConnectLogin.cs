using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace Moderato.AspNetCore.Identity;

internal static class OpenIdConnectLogin
{
    // Null: the ID token has no subject.
    public static UserLoginInfo? Of(ClaimsPrincipal idToken, string scheme, string? displayName)
    {
        if (idToken.FindFirst("sub") is not { } subject)
            return null;

        var issuer = idToken.FindFirst("iss")?.Value ?? subject.Issuer;
        // Entra ID: the object id is stable across apps; its sub is pairwise per app.
        return new UserLoginInfo(
            $"{scheme}|{issuer}",
            idToken.FindFirst("oid")?.Value ?? subject.Value,
            displayName);
    }
}
