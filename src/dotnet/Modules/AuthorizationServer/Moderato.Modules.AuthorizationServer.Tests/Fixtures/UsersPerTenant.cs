using Microsoft.AspNetCore.Identity;
using Moderato.AspNetCore.Identity;

namespace Moderato.Modules.AuthorizationServer.Tests;

// Says that each tenant has its own users, as the identity module does.
internal sealed class UsersPerTenant : IAppUserStore
{
    private readonly InMemoryAppUserStore _users = new();

    public bool HasUsersPerTenant => true;

    public ValueTask<AppUser?> FindByIdAsync(AppUserId id, CancellationToken ct) => _users.FindByIdAsync(id, ct);

    public ValueTask<AppUser?> FindByLoginAsync(string loginProvider, string providerKey, CancellationToken ct) =>
        _users.FindByLoginAsync(loginProvider, providerKey, ct);

    public ValueTask<bool> CreateAsync(AppUser user, UserLoginInfo login, CancellationToken ct) =>
        _users.CreateAsync(user, login, ct);

    public ValueTask UpdateAsync(AppUser user, CancellationToken ct) => _users.UpdateAsync(user, ct);

    public ValueTask SetRolesAsync(AppUserId user, IReadOnlyList<string> roles, CancellationToken ct) =>
        _users.SetRolesAsync(user, roles, ct);

    public ValueTask<bool> AddLoginAsync(AppUserId user, UserLoginInfo login, CancellationToken ct) =>
        _users.AddLoginAsync(user, login, ct);

    public ValueTask<IReadOnlyList<UserLoginInfo>> GetLoginsAsync(AppUserId user, CancellationToken ct) =>
        _users.GetLoginsAsync(user, ct);
}
