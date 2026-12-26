using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Bff;

/// <summary>Keeps who is signed in where, next to the session store: the list of a user's devices, the sign-in history,
/// and ending a session from another device. The identity module (<c>AddIdentityModule</c>) registers it; the SQL
/// Server session store registers one for the users no module keeps, asked last in any order of registration. Of the
/// others the last registered one that keeps a user counts.
/// Without any there is no list and <c>/bff/sessions</c> does not exist.</summary>
public interface IUserSessions
{
    /// <summary>Keeps a new session, before its cookie is set.</summary>
    /// <returns><see langword="false"/> when the user is not kept here: nothing checks or lists this
    /// session.</returns>
    Task<bool> StartAsync(NewUserSession session, CancellationToken ct);

    /// <summary>Asked at every request of a kept session.</summary>
    /// <param name="sessionId">The session (<see cref="BffDefaults.SessionIdClaimType"/>).</param>
    /// <param name="expiresAt">When it ends without another request.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns><see langword="false"/> when the session was ended: the request is not signed in.</returns>
    Task<bool> ContinueAsync(string sessionId, DateTimeOffset expiresAt, CancellationToken ct);

    /// <summary>Ends these sessions and no other; an unknown or ended one is skipped.</summary>
    Task EndAsync(IReadOnlyCollection<string> sessionIds, CancellationToken ct);

    /// <summary>The sessions of a user, the last sign-in first: every open one, and the latest that ended.</summary>
    Task<IReadOnlyList<UserSession>> ListAsync(string userId, CancellationToken ct);
}

/// <summary>A sign-in that succeeded.</summary>
/// <param name="SessionId">The session (<see cref="BffDefaults.SessionIdClaimType"/>).</param>
/// <param name="UserId">The user (<c>sub</c>).</param>
/// <param name="Scheme">The sign-in scheme.</param>
/// <param name="ExpiresAt">When it ends without another request.</param>
public sealed record NewUserSession(
    string SessionId,
    string UserId,
    string Scheme,
    DateTimeOffset ExpiresAt
)
{
    /// <summary>The tenant of the session; <see langword="null"/> for a user of the platform or an app without
    /// tenants.</summary>
    public TenantId? TenantId { get; init; }

    /// <summary>How the browser names itself and its device (the <c>User-Agent</c> header).</summary>
    public string? UserAgent { get; init; }

    /// <summary>The IP address of the client.</summary>
    public string? IpAddress { get; init; }
}

/// <summary>A session of a user, open or ended.</summary>
/// <param name="Id">The key to end it with.</param>
/// <param name="SessionId">The session (<see cref="BffDefaults.SessionIdClaimType"/>): never send it to a
/// client.</param>
/// <param name="Scheme">The sign-in scheme.</param>
/// <param name="SignedInAt">When the user signed in.</param>
/// <param name="LastSeenAt">The last request, some minutes exact.</param>
/// <param name="IsOpen">Whether it still works.</param>
public sealed record UserSession(
    Guid Id,
    string SessionId,
    string Scheme,
    DateTimeOffset SignedInAt,
    DateTimeOffset LastSeenAt,
    bool IsOpen
)
{
    /// <summary>How the browser named itself and its device; <see langword="null"/> once it is too old to
    /// keep.</summary>
    public string? UserAgent { get; init; }

    /// <summary>The IP address at the sign-in; <see langword="null"/> once it is too old to keep.</summary>
    public string? IpAddress { get; init; }
}
