using System.Security.Claims;

namespace Moderato.Context;

/// <summary>
/// The settable <see cref="ICurrentUser"/> of a DI scope (scoped). Set once, by the edge that knows the user.
/// </summary>
public sealed class CurrentUserAccessor : ICurrentUser
{
    private ClaimsPrincipal? _signedIn;
    private ClaimsPrincipal? _principal;

    /// <inheritdoc/>
    public string? UserId { get; private set; }

    /// <inheritdoc/>
    public string? SystemActor { get; private set; }

    /// <inheritdoc/>
    public string? TriggeredByUserId { get; private set; }

    /// <inheritdoc/>
    public ClaimsPrincipal Principal => _principal ?? CurrentUserPrincipal.Of(UserId);

    /// <summary>Sets the user of this scope. Setting the same user again is allowed; another user is an
    /// error.</summary>
    /// <param name="userId">The user ID.</param>
    /// <exception cref="ArgumentException"><paramref name="userId"/> is empty.</exception>
    /// <exception cref="InvalidOperationException">The scope already has another user.</exception>
    public void Set(string userId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        if (UserId is not null && !string.Equals(UserId, userId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("This scope already has another user; a scope belongs to one user.");
        }

        if (SystemActor is not null)
        {
            throw new InvalidOperationException(
                $"This scope runs as '{SystemActor}'; do the work of a user in a scope of its own.");
        }

        UserId = userId;
    }

    /// <summary>Makes a system actor do the work of this scope, with full rights within the tenant of the
    /// scope; the user the scope had becomes <see cref="TriggeredByUserId"/>. Jobs and message handlers run this way
    /// already; call it for other work without a user: a hosted service, a webhook.</summary>
    /// <param name="actor">The name: <see cref="SystemActors"/>.</param>
    public void RunAsSystem(string actor)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actor);
        if (actor.Length > SystemActors.MaxLength)
        {
            throw new ArgumentException(
                $"The name of a system actor has at most {SystemActors.MaxLength} characters.",
                nameof(actor));
        }

        TriggeredByUserId = UserId ?? TriggeredByUserId;
        UserId = null;
        SystemActor = actor;
        _signedIn = null;
        _principal = CurrentUserPrincipal.OfSystem(actor);
    }

    internal void Restore(string actor, string? triggeredByUserId)
    {
        RunAsSystem(actor);
        TriggeredByUserId = triggeredByUserId;
    }

    internal void TriggeredBy(string userId) => TriggeredByUserId = userId;

    /// <summary>Sets the user of this scope with the principal the edge signed in. <see cref="Principal"/> is a copy
    /// with <paramref name="userId"/> added, so an owner rule reads the same user ID on every edge.</summary>
    /// <exception cref="ArgumentException"><paramref name="userId"/> is empty.</exception>
    /// <exception cref="InvalidOperationException">The scope already has another user or another principal.</exception>
    public void Set(string userId, ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        if (_signedIn is not null && !ReferenceEquals(_signedIn, principal))
        {
            throw new InvalidOperationException(
                "This scope already has another principal; a scope belongs to one user.");
        }

        Set(userId);
        _principal ??= CurrentUserPrincipal.Stamped(principal, userId);
        _signedIn = principal;
    }
}
