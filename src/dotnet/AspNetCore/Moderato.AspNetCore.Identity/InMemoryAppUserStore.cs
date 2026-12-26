using System.Collections.Concurrent;
using Microsoft.AspNetCore.Identity;

namespace Moderato.AspNetCore.Identity;

/// <summary>
/// App users in memory, for tests and prototypes (<c>UseInMemoryAppUserStore()</c>): a restart forgets every app user,
/// so the same person gets a new app user id. One pool for all tenants. Not for production.
/// </summary>
public sealed class InMemoryAppUserStore : IAppUserStore
{
    private readonly Lock _gate = new();
    private readonly ConcurrentDictionary<AppUserId, AppUser> _users = new();
    private readonly ConcurrentDictionary<(string Provider, string Key), (AppUserId User, UserLoginInfo Login)>
        _logins = new();

    /// <inheritdoc/>
    public ValueTask<AppUser?> FindByIdAsync(AppUserId id, CancellationToken ct) =>
        ValueTask.FromResult(_users.TryGetValue(id, out var user) ? user : null);

    /// <inheritdoc/>
    public ValueTask<AppUser?> FindByLoginAsync(string loginProvider, string providerKey, CancellationToken ct) =>
        ValueTask.FromResult(
            _logins.TryGetValue((loginProvider, providerKey), out var login) && _users.TryGetValue(
                login.User,
                out var user) ? user : null);

    /// <inheritdoc/>
    public ValueTask<bool> CreateAsync(AppUser user, UserLoginInfo login, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(login);
        lock (_gate)
        {
            if (_logins.ContainsKey((login.LoginProvider, login.ProviderKey)))
                return ValueTask.FromResult(false);

            if (!_users.TryAdd(user.Id, user))
                throw new InvalidOperationException($"App user {user.Id} exists already.");

            _logins[(login.LoginProvider, login.ProviderKey)] = (user.Id, login);
            return ValueTask.FromResult(true);
        }
    }

    /// <inheritdoc/>
    public ValueTask UpdateAsync(AppUser user, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(user);
        lock (_gate)
        {
            _ = Existing(user.Id);
            _users[user.Id] = user;
        }

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    public ValueTask SetRolesAsync(AppUserId user, IReadOnlyList<string> roles, CancellationToken ct)
    {
        lock (_gate)
            _users[user] = Existing(user) with { Roles = roles };

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    public ValueTask<bool> AddLoginAsync(AppUserId user, UserLoginInfo login, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(login);
        lock (_gate)
            return ValueTask.FromResult(
                _logins.GetOrAdd((login.LoginProvider, login.ProviderKey), (user, login)).User == user);
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<UserLoginInfo>> GetLoginsAsync(AppUserId user, CancellationToken ct) =>
        ValueTask.FromResult<IReadOnlyList<UserLoginInfo>>(
            [.. _logins.Values.Where(login => login.User == user).Select(login => login.Login)]);

    private AppUser Existing(AppUserId user) => _users.TryGetValue(user, out var existing)
        ? existing
        : throw new InvalidOperationException($"App user {user} does not exist.");
}
