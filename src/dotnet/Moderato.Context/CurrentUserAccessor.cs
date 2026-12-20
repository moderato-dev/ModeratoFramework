using System.Security.Claims;

namespace Moderato.Context;

/// <summary>The settable <see cref="ICurrentUser"/> of a DI scope (scoped). Set once, by the edge that knows the user.</summary>
public sealed class CurrentUserAccessor : ICurrentUser
{
    private ClaimsPrincipal? _principal;

    /// <inheritdoc/>
    public string? UserId { get; private set; }

    /// <inheritdoc/>
    public ClaimsPrincipal Principal => _principal ?? CurrentUserPrincipal.Of(UserId);

    /// <summary>Sets the user of this scope. Setting the same user again is allowed; another user is an error.</summary>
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

        UserId = userId;
    }

    /// <summary>
    /// Sets the user of this scope with the principal the edge signed in (its permissions included), for authorization. Adds one
    /// identity with <paramref name="userId"/> to <paramref name="principal"/>, so an owner rule reads the configured user ID on every edge.
    /// </summary>
    /// <param name="userId">The user ID, read from <paramref name="principal"/>.</param>
    /// <param name="principal">The signed-in principal.</param>
    /// <exception cref="ArgumentException"><paramref name="userId"/> is empty.</exception>
    /// <exception cref="InvalidOperationException">The scope already has another user or another principal.</exception>
    public void Set(string userId, ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        if (_principal is not null && !ReferenceEquals(_principal, principal))
        {
            throw new InvalidOperationException("This scope already has another principal; a scope belongs to one user.");
        }

        Set(userId);
        CurrentUserPrincipal.Stamp(principal, userId);
        _principal = principal;
    }
}
