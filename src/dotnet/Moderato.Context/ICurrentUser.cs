using System.Security.Claims;

namespace Moderato.Context;

/// <summary>
/// The user of the current DI scope, host-neutral: the ASP.NET Core adapter sets it from the claims, the context
/// propagation carries it to messages and jobs. Only the user ID travels: no names, tokens or permissions. A message
/// or job runs as a system actor, not as that user (ADR-0068).
/// </summary>
public interface ICurrentUser
{
    /// <summary>
    /// The user ID (e.g. the <c>oid</c> or <c>sub</c> claim), or <see langword="null"/> when anonymous or system work.
    /// </summary>
    string? UserId { get; }

    /// <summary>Who does the work when it is not a user: <see cref="SystemActors"/>, e.g.
    /// <c>system:job:reservations.expire-hold</c>. <see langword="null"/> for a user and for an anonymous
    /// caller.</summary>
    string? SystemActor => null;

    /// <summary>The user behind the system actor: who started or scheduled the job, or caused the message. For show:
    /// it gives no rights.</summary>
    string? TriggeredByUserId => null;

    /// <summary>The principal to authorize (<c>IAuthorizationService</c>): the signed-in principal over HTTP, with
    /// <see cref="UserId"/> as the claim <c>ModeratoClaimTypes.CurrentUserId</c> that <c>FindUserId()</c> reads; the
    /// system actor in a message or job, which may do everything within its tenant; anonymous without either.</summary>
    ClaimsPrincipal Principal => CurrentUserPrincipal.Of(UserId);
}
