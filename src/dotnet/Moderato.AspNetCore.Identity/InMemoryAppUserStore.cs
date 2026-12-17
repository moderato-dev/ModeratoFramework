using System.Collections.Concurrent;
using Microsoft.AspNetCore.Identity;

namespace Moderato.AspNetCore.Identity;

/// <summary>
/// App users in memory, for tests and prototypes (<c>UseInMemoryAppUserStore()</c>): a restart forgets every app user, so the
/// same person gets a new app user id. Not for production.
/// </summary>
public sealed class InMemoryAppUserStore : IAppUserStore
{
    private readonly ConcurrentDictionary<AppUserId, AppUser> _users = new();
    private readonly ConcurrentDictionary<(string Provider, string Key), (AppUserId User, UserLoginInfo Login)> _logins = new();

    /// <inheritdoc/>
    public ValueTask<AppUser?> FindByIdAsync(AppUserId id, CancellationToken ct) =>
        ValueTask.FromResult(_users.TryGetValue(id, out var user) ? user : null);

    /// <inheritdoc/>
    public ValueTask<AppUser?> FindByLoginAsync(string loginProvider, string providerKey, CancellationToken ct) =>
        ValueTask.FromResult(_logins.TryGetValue((loginProvider, providerKey), out var login) && _users.TryGetValue(login.User, out var user) ? user : null);

    /// <inheritdoc/>
    public ValueTask CreateAsync(AppUser user, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (!_users.TryAdd(user.Id, user))
            throw new InvalidOperationException($"App user {user.Id} exists already.");

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    public ValueTask UpdateAsync(AppUser user, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (!_users.ContainsKey(user.Id))
            throw new InvalidOperationException($"App user {user.Id} does not exist.");

        _users[user.Id] = user;
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    public ValueTask AddLoginAsync(AppUserId user, UserLoginInfo login, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(login);
        var existing = _logins.GetOrAdd((login.LoginProvider, login.ProviderKey), (user, login));
        if (existing.User != user)
            throw new InvalidOperationException("The login belongs to another app user.");

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<UserLoginInfo>> GetLoginsAsync(AppUserId user, CancellationToken ct) =>
        ValueTask.FromResult<IReadOnlyList<UserLoginInfo>>([.. _logins.Values.Where(login => login.User == user).Select(login => login.Login)]);
}
