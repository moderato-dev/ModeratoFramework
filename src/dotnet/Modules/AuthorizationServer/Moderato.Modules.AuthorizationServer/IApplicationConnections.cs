using Moderato.AspNetCore.Identity;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.AuthorizationServer;

/// <summary>The connections applications have to the app as a user (OAuth, one tenant each), for the admin screen and
/// the account page. Ending one stops its access and refresh tokens at once (AA-D3), forgets its remembered consent
/// and is a security event (<c>ConsentWithdrawn</c>). Personal keys: <see cref="IPersonalKeys"/>. The caller decides
/// who gets which scope.</summary>
public interface IApplicationConnections
{
    /// <summary>The working connections a scope shows, newest first.</summary>
    Task<IReadOnlyList<ApplicationConnection>> ListAsync(ConnectionScope scope, CancellationToken ct);

    /// <summary>Ends one connection.</summary>
    /// <returns><see langword="false"/> when the scope shows no such working connection.</returns>
    Task<bool> EndAsync(ConnectionScope scope, Guid id, CancellationToken ct);

    /// <summary>Ends every working connection the scope shows, of one application or of all.</summary>
    /// <returns>How many connections ended.</returns>
    Task<int> EndAllAsync(ConnectionScope scope, string? clientId, CancellationToken ct);
}

/// <summary>A working connection of an application.</summary>
/// <param name="Id">Its ID.</param>
/// <param name="UserId">The user it acts as.</param>
/// <param name="ClientId">The OAuth client ID of the application.</param>
/// <param name="DisplayName">The name people see; <see langword="null"/>: none, show the client ID.</param>
/// <param name="Kind">What kind of application it is.</param>
/// <param name="IsVerified">Whether the name can be believed
/// (<see cref="ApplicationRegistration.IsVerified"/>).</param>
/// <param name="PermissionGroups">What the user gave it.</param>
/// <param name="TenantId">The tenant it works in; <see langword="null"/>: the app has no tenants.</param>
/// <param name="ConnectedAt">When the user connected it.</param>
public sealed record ApplicationConnection(
    Guid Id,
    string UserId,
    string ClientId,
    string? DisplayName,
    ApplicationKind Kind,
    bool IsVerified,
    IReadOnlyList<string> PermissionGroups,
    string? TenantId,
    DateTimeOffset ConnectedAt
);

/// <summary>Which connections an admin may see: a user's own, a tenant's, or all.</summary>
public sealed record ConnectionScope
{
    private ConnectionScope()
    {
    }

    /// <summary>Every connection of the platform.</summary>
    public static ConnectionScope Platform { get; } = new();

    internal AppUserId? User { get; private init; }

    internal TenantId? Tenant { get; private init; }

    /// <summary>The connections of one user, in every tenant.</summary>
    public static ConnectionScope OfUser(AppUserId user) => new() { User = user };

    /// <summary>The connections that work in one tenant.</summary>
    public static ConnectionScope OfTenant(TenantId tenant) => new() { Tenant = tenant };
}
