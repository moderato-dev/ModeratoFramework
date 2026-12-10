namespace Moderato.Context;

/// <summary>The settable <see cref="ICurrentUser"/> of a DI scope (scoped). Set once, by the edge that knows the user.</summary>
public sealed class CurrentUserAccessor : ICurrentUser
{
    /// <inheritdoc/>
    public string? UserId { get; private set; }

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
}
