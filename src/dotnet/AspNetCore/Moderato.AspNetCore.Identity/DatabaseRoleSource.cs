using System.Security.Claims;

namespace Moderato.AspNetCore.Identity;

/// <summary>
/// Roles managed in the app: the app user's roles in the <see cref="IAppUserStore"/> (<c>RoleSource:Kind =
/// Database</c>, the default).
/// </summary>
/// <param name="store">The app users.</param>
public sealed class DatabaseRoleSource(
    IAppUserStore store
) : IRoleSource
{
    /// <inheritdoc/>
    public async ValueTask<IReadOnlyList<string>> GetRolesAsync(
        AppUserId user,
        string scheme,
        ClaimsPrincipal? signIn,
        CancellationToken ct) =>
        (await store.FindByIdAsync(user, ct).ConfigureAwait(false))?.Roles ?? [];
}
