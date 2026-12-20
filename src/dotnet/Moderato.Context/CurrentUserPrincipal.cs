using System.Security.Claims;

namespace Moderato.Context;

internal static class CurrentUserPrincipal
{
    public const string AuthenticationType = "Moderato.Context";

    public static ClaimsPrincipal Of(string? userId) => userId is null
        ? new ClaimsPrincipal(new ClaimsIdentity())
        : new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId)], AuthenticationType));
}
