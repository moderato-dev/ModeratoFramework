using Moderato.AspNetCore.Identity;
using Moderato.Modules.AuthorizationServer.Infrastructure.Database;
using Moderato.MultiTenancy.Primitives;
using Moderato.Units.Primitives;

namespace Moderato.Modules.AuthorizationServer;

/// <summary>The personal keys of users: a secret sent as <c>Authorization: Bearer</c> to the token endpoints and MCP,
/// as one user, with the picked permission groups (the app allows some with <c>AllowPersonalKeys</c>), never more
/// than the user may do. A blocked user, revoked or expired key, suspended tenant: 401. Audit: user and
/// <see cref="PersonalKeyInfo.ClientId"/>; creating and revoking are security events.</summary>
public interface IPersonalKeys
{
    /// <summary>Makes a key; <paramref name="scheme"/> (<c>BffDefaults.SignInSchemeClaimType</c>) gives the
    /// roles. The secret is only in the answer: the app keeps its hash.</summary>
    /// <exception cref="ArgumentException">The name, expiry, permission groups or tenants are not allowed.</exception>
    Task<CreatedPersonalKey> CreateAsync(AppUserId user, string scheme, NewPersonalKey key, CancellationToken ct);

    /// <summary>The keys of a user, revoked ones last; never a secret.</summary>
    Task<IReadOnlyList<PersonalKeyInfo>> ListAsync(AppUserId user, CancellationToken ct);

    /// <summary>Duplicates a key: a new key with the same name, permission groups and tenants, a new secret and the
    /// given expiry. The old key keeps working until it is revoked or ends. The limits of now apply. A security event
    /// (<c>KeyCreated</c>).</summary>
    /// <returns><see langword="null"/> when the user has no such key, or it is revoked.</returns>
    /// <exception cref="ArgumentException">The expiry or a permission group is not allowed.</exception>
    Task<CreatedPersonalKey?> DuplicateAsync(AppUserId user, Guid id, DateTimeOffset expiresAt, CancellationToken ct);

    /// <summary>Stops a key for good.</summary>
    /// <returns><see langword="false"/> when the user has no such key, or it was revoked already.</returns>
    Task<bool> RevokeAsync(AppUserId user, Guid id, CancellationToken ct);

    /// <summary>The keys a scope shows that match the filter, newest first, one list for every admin screen. The
    /// caller decides who gets which scope.</summary>
    Task<IReadOnlyList<PersonalKeyInfo>> FindAsync(
        PersonalKeyScope scope,
        PersonalKeyFilter filter,
        CancellationToken ct);

    /// <summary>How many keys <see cref="RevokeMatchingAsync"/> would stop with the same arguments (revoked ones count
    /// only when the filter includes them).</summary>
    Task<int> CountAsync(PersonalKeyScope scope, PersonalKeyFilter filter, CancellationToken ct);

    /// <summary>Revokes every working key the scope shows that matches the filter, on every page of the list.</summary>
    /// <returns>How many keys stopped.</returns>
    Task<int> RevokeMatchingAsync(PersonalKeyScope scope, PersonalKeyFilter filter, CancellationToken ct);

    /// <summary>Revokes the chosen keys; IDs outside the scope are ignored.</summary>
    /// <returns>How many keys stopped.</returns>
    Task<int> RevokeSelectedAsync(PersonalKeyScope scope, IReadOnlyCollection<Guid> ids, CancellationToken ct);
}

/// <summary>A key to make.</summary>
/// <param name="Name">What the user calls it, at most 100 characters.</param>
/// <param name="ExpiresAt">When it stops: in the future, within <c>PersonalKeyMaximumLifetime</c>.</param>
/// <param name="PermissionGroups">At least one, each allowed for keys.</param>
public sealed record NewPersonalKey(string Name, DateTimeOffset ExpiresAt, IReadOnlyList<string> PermissionGroups)
{
    /// <summary>The tenants the key works in. Empty: the tenant of the current scope.</summary>
    public IReadOnlyList<TenantId> Tenants { get; init; } = [];

    /// <summary>The units the key works in, with everything below them: a request in another unit, or in none, is
    /// refused (403). Empty: not limited to units.</summary>
    public IReadOnlyList<UnitId> Units { get; init; } = [];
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
    /// <summary>The owner.</summary>
    public string UserId { get; init; } = "";

    /// <summary>The units it works in; empty: not limited to units.</summary>
    public IReadOnlyList<UnitId> Units { get; init; } = [];

    /// <summary>When the key last worked (at most a minute late); <see langword="null"/>: never.</summary>
    public DateTimeOffset? LastUsedAt { get; init; }

    /// <summary>The client ID the audit has as <c>application</c> for this key's requests.</summary>
    public string ClientId => PersonalKeys.ClientIdOf(Id);
}

/// <summary>A new or duplicated key.</summary>
/// <param name="Key">The key.</param>
/// <param name="Secret">The secret to send as a bearer token. Shown once.</param>
public sealed record CreatedPersonalKey(PersonalKeyInfo Key, string Secret);

/// <summary>Which keys an admin may see: a user's own, a tenant's, or all.</summary>
public sealed record PersonalKeyScope
{
    private PersonalKeyScope()
    {
    }

    /// <summary>Every key of the platform.</summary>
    public static PersonalKeyScope Platform { get; } = new();

    internal AppUserId? User { get; private init; }

    internal TenantId? Tenant { get; private init; }

    /// <summary>The keys of one user.</summary>
    public static PersonalKeyScope OfUser(AppUserId user) => new() { User = user };

    /// <summary>The keys that work in one tenant.</summary>
    public static PersonalKeyScope OfTenant(TenantId tenant) => new() { Tenant = tenant };
}

/// <summary>What a list of keys is narrowed to; every set value must match.</summary>
public sealed record PersonalKeyFilter
{
    /// <summary>The owner.</summary>
    public AppUserId? User { get; init; }

    /// <summary>A tenant the key works in.</summary>
    public TenantId? Tenant { get; init; }

    /// <summary>A unit the key is limited to.</summary>
    public UnitId? Unit { get; init; }

    /// <summary>A permission group the key has.</summary>
    public string? PermissionGroup { get; init; }

    /// <summary>Keys that end before this moment.</summary>
    public DateTimeOffset? ExpiresBefore { get; init; }

    /// <summary>Keys that end after this moment.</summary>
    public DateTimeOffset? ExpiresAfter { get; init; }

    /// <summary>Keys not used since this moment, including keys never used.</summary>
    public DateTimeOffset? NotUsedSince { get; init; }

    /// <summary>Also the revoked keys. Default false.</summary>
    public bool IsRevokedIncluded { get; init; }
}
