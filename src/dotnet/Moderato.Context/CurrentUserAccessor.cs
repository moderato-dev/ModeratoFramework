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
    public ClaimsPrincipal Principal => _principal ?? CurrentUserPrincipal.Of(UserId);

    /// <summary>
    /// Sets the user of this scope. Setting the same user again is allowed; another user is an error.
    /// </summary>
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
    /// Sets the user of this scope with the principal the edge signed in (its permissions included), for authorization.
    /// <see cref="Principal"/> is a copy of <paramref name="principal"/> with one identity holding
    /// <paramref name="userId"/> added, so an owner rule reads the configured user ID on every edge;
    /// <paramref name="principal"/> itself is left unchanged.
    /// </summary>
    /// <param name="userId">The user ID, read from <paramref name="principal"/>.</param>
    /// <param name="principal">The signed-in principal.</param>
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
