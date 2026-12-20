using System.Security.Claims;

namespace Moderato.Context;

/// <summary>
/// The user of the current DI scope, host-neutral: the ASP.NET Core adapter sets it from the claims, the context propagation
/// restores it for messages and jobs. Only the user ID travels: no names, no tokens, no permissions.
/// </summary>
public interface ICurrentUser
{
    /// <summary>The user ID (e.g. the <c>oid</c> or <c>sub</c> claim), or <see langword="null"/> when anonymous or system work.</summary>
    string? UserId { get; }

    /// <summary>
    /// The principal to authorize (<c>IAuthorizationService</c>): the signed-in principal over HTTP; in a message or job one
    /// authenticated identity with only the <see cref="ClaimTypes.NameIdentifier"/> claim; anonymous without a user.
    /// </summary>
    ClaimsPrincipal Principal => CurrentUserPrincipal.Of(UserId);
}
