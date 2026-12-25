using Moderato.AspNetCore.Identity;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.AuthorizationServer;

/// <summary>The personal keys of users: a secret a program sends as <c>Authorization: Bearer</c> to the endpoints that
/// take an access token and to MCP, as one user, with the permission groups the user picked (the app allows some with
/// <c>AllowPersonalKeys</c>) and never more than the user may do. The audit has the user and, as application,
/// <see cref="PersonalKeyInfo.ClientId"/>. A blocked user, a revoked or expired key, a suspended tenant: 401.
/// Creating and revoking are security events.</summary>
public interface IPersonalKeys
{
    /// <summary>Makes a key. The secret is only in the answer: the app keeps its hash.</summary>
    /// <param name="user">The owner.</param>
    /// <param name="scheme">The sign-in scheme of the session the user is in
    /// (<c>BffDefaults.SignInSchemeClaimType</c>): the user's roles come from it.</param>
    /// <param name="key">What the key is for.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <exception cref="ArgumentException">The name, expiry, permission groups or tenants are not allowed.</exception>
    Task<CreatedPersonalKey> CreateAsync(AppUserId user, string scheme, NewPersonalKey key, CancellationToken ct);

    /// <summary>The keys of a user, revoked ones last; never a secret.</summary>
    Task<IReadOnlyList<PersonalKeyInfo>> ListAsync(AppUserId user, CancellationToken ct);

    /// <summary>Gives the key a new secret, the same name, permission groups and tenants, and a new expiry. The old
    /// secret stops at once.</summary>
    /// <returns><see langword="null"/> when the user has no such key, or it is revoked.</returns>
    /// <exception cref="ArgumentException">The expiry is not allowed.</exception>
    Task<CreatedPersonalKey?> RegenerateAsync(AppUserId user, Guid id, DateTimeOffset expiresAt, CancellationToken ct);

    /// <summary>Stops a key for good.</summary>
    /// <returns><see langword="false"/> when the user has no such key, or it was revoked already.</returns>
    Task<bool> RevokeAsync(AppUserId user, Guid id, CancellationToken ct);
}

/// <summary>A key to make.</summary>
/// <param name="Name">What the user calls it, at most 100 characters.</param>
/// <param name="ExpiresAt">When it stops: in the future, within <c>PersonalKeyMaximumLifetime</c>.</param>
/// <param name="PermissionGroups">At least one, each allowed for keys.</param>
public sealed record NewPersonalKey(string Name, DateTimeOffset ExpiresAt, IReadOnlyList<string> PermissionGroups)
{
    /// <summary>The tenants the key works in. Empty: the tenant of the current scope.</summary>
    public IReadOnlyList<TenantId> Tenants { get; init; } = [];
}

/// <summary>A key as the list shows it.</summary>
/// <param name="Id">Its ID.</param>
/// <param name="Name">The user's name for it.</param>
/// <param name="Prefix">The start of the secret, to recognise the key.</param>
/// <param name="PermissionGroups">What it may use.</param>
/// <param name="Tenants">The tenants it works in; empty: any tenant the user is in.</param>
/// <param name="CreatedAt">When it was made.</param>
/// <param name="ExpiresAt">When it stops.</param>
/// <param name="RevokedAt">When the user revoked it; <see langword="null"/> while it works.</param>
public sealed record PersonalKeyInfo(
    Guid Id,
    string Name,
    string Prefix,
    IReadOnlyList<string> PermissionGroups,
    IReadOnlyList<TenantId> Tenants,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? RevokedAt
)
{
    /// <summary>The client ID the audit has as <c>application</c> for this key's requests.</summary>
    public string ClientId => PersonalKeys.ClientIdOf(Id);
}

/// <summary>A new or regenerated key.</summary>
/// <param name="Key">The key.</param>
/// <param name="Secret">The secret to send as a bearer token. Shown once.</param>
public sealed record CreatedPersonalKey(PersonalKeyInfo Key, string Secret);
