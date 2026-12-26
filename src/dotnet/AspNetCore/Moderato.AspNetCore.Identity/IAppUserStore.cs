using Microsoft.AspNetCore.Identity;

namespace Moderato.AspNetCore.Identity;

/// <summary>
/// App users and their logins, in ASP.NET Core Identity's login vocabulary (<see cref="UserLoginInfo"/>,
/// <c>IUserLoginStore</c>). The identity module stores them in ASP.NET Core Identity's tables (ADR-0062), in the tenant
/// of the scope; <see cref="InMemoryAppUserStore"/> serves tests and prototypes.
/// </summary>
public interface IAppUserStore
{
    /// <summary>Whether every tenant has app users of its own (ADR-0062). Then an app user of a tenant is a member of
    /// it, also when the identity provider names no tenant.</summary>
    bool HasUsersPerTenant => false;

    /// <summary>Finds an app user by id.</summary>
    /// <param name="id">The app user id.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The app user, or <see langword="null"/>.</returns>
    ValueTask<AppUser?> FindByIdAsync(AppUserId id, CancellationToken ct);

    /// <summary>Finds the app user a login belongs to.</summary>
    /// <param name="loginProvider">The login provider (<see cref="UserLoginInfo.LoginProvider"/>).</param>
    /// <param name="providerKey">The key at that provider (<see cref="UserLoginInfo.ProviderKey"/>).</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The app user, or <see langword="null"/> when the login is unknown.</returns>
    ValueTask<AppUser?> FindByLoginAsync(string loginProvider, string providerKey, CancellationToken ct);

    /// <summary>The app users with this email address, in the tenant of the scope: a new login with the address of one
    /// of them follows <see cref="ModeratoIdentityOptions.KnownEmail"/>. Default: none, the store keeps no
    /// addresses.</summary>
    /// <param name="email">The address, compared without case.</param>
    /// <param name="ct">The cancellation token.</param>
    ValueTask<IReadOnlyList<AppUserEmail>> FindByEmailAsync(string email, CancellationToken ct) =>
        ValueTask.FromResult<IReadOnlyList<AppUserEmail>>([]);

    /// <summary>Adds an app user together with its first login, in one step: a login (provider + key) belongs to one
    /// app user, so the store keeps it unique (a unique index) and creates nothing when the login is taken, e.g. by a
    /// concurrent first sign-in.</summary>
    /// <returns><see langword="false"/> when the login belongs to an app user already; nothing was created.</returns>
    ValueTask<bool> CreateAsync(AppUser user, UserLoginInfo login, CancellationToken ct);

    /// <summary>Replaces an app user's name, state and roles.</summary>
    /// <param name="user">The app user.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task.</returns>
    ValueTask UpdateAsync(AppUser user, CancellationToken ct);

    /// <summary>Replaces an app user's roles and nothing else: a sign-in copies them while an admin may disable the
    /// user. Unchanged roles change nothing.</summary>
    ValueTask SetRolesAsync(AppUserId user, IReadOnlyList<string> roles, CancellationToken ct);

    /// <summary>As <see cref="SetRolesAsync"/>, for roles the role source gives during a session. It does not end the
    /// user's sessions: they follow the new roles. Default: <see cref="SetRolesAsync"/>.</summary>
    /// <param name="user">The app user id.</param>
    /// <param name="roles">The roles.</param>
    /// <param name="ct">The cancellation token.</param>
    ValueTask RefreshRolesAsync(AppUserId user, IReadOnlyList<string> roles, CancellationToken ct) =>
        SetRolesAsync(user, roles, ct);

    /// <summary>Keeps what the identity provider said at this sign-in, before the session starts. A value that is
    /// <see langword="null"/> changes nothing. Default: not kept.</summary>
    /// <param name="user">The app user id.</param>
    /// <param name="profile">The name and e-mail address.</param>
    /// <param name="ct">The cancellation token.</param>
    ValueTask KeepProviderProfileAsync(AppUserId user, ProviderProfile profile, CancellationToken ct) =>
        ValueTask.CompletedTask;

    /// <summary>The role source has just given the app user's roles, changed or not: an administrator sees when that
    /// last happened. A store that does not keep it does nothing.</summary>
    ValueTask MarkRolesSyncedAsync(AppUserId user, CancellationToken ct) => ValueTask.CompletedTask;

    /// <summary>Adds a login to an app user. A login (provider + key) belongs to one app user: the store keeps it
    /// unique.</summary>
    /// <returns><see langword="false"/> when the login belongs to another app user; <see langword="true"/> when it is
    /// (now) this one's.</returns>
    ValueTask<bool> AddLoginAsync(AppUserId user, UserLoginInfo login, CancellationToken ct);

    /// <summary>The logins of an app user.</summary>
    /// <param name="user">The app user id.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The logins.</returns>
    ValueTask<IReadOnlyList<UserLoginInfo>> GetLoginsAsync(AppUserId user, CancellationToken ct);
}
