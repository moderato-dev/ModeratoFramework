using Microsoft.AspNetCore.Identity;

namespace Moderato.AspNetCore.Identity;

/// <summary>
/// App users and their logins, in ASP.NET Core Identity's login vocabulary (<see cref="UserLoginInfo"/>,
/// <c>IUserLoginStore</c>). The identity module stores them in its database; <see cref="InMemoryAppUserStore"/> serves
/// tests and prototypes.
/// </summary>
public interface IAppUserStore
{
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

    /// <summary>
    /// Adds an app user together with its first login, in one step: a login (provider + key) belongs to one app user,
    /// so the store keeps it unique (a unique index) and creates nothing when the login is taken, e.g. by a concurrent
    /// first sign-in.
    /// </summary>
    /// <param name="user">The app user.</param>
    /// <param name="login">Its first login.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns><see langword="false"/> when the login belongs to an app user already; nothing was created.</returns>
    ValueTask<bool> CreateAsync(AppUser user, UserLoginInfo login, CancellationToken ct);

    /// <summary>Replaces an app user's name, state and roles.</summary>
    /// <param name="user">The app user.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task.</returns>
    ValueTask UpdateAsync(AppUser user, CancellationToken ct);

    /// <summary>
    /// Adds a login to an app user. A login (provider + key) belongs to one app user: the store keeps it unique.
    /// </summary>
    /// <param name="user">The app user id.</param>
    /// <param name="login">The login.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns><see langword="false"/> when the login belongs to another app user; <see langword="true"/> when it is
    /// (now) this one's.</returns>
    ValueTask<bool> AddLoginAsync(AppUserId user, UserLoginInfo login, CancellationToken ct);

    /// <summary>The logins of an app user.</summary>
    /// <param name="user">The app user id.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The logins.</returns>
    ValueTask<IReadOnlyList<UserLoginInfo>> GetLoginsAsync(AppUserId user, CancellationToken ct);
}
