using System.Security.Claims;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Identity;

/// <summary>
/// Roles from the sign-in's claims (<c>RoleSource:Kind = Claims</c>): the <c>RoleSource:ClaimType</c> values of a
/// sign-in through a scheme in <c>RoleSource:Schemes</c>, mapped through <c>RoleMap</c> (unmapped values grant
/// nothing). Otherwise (a sign-in through another scheme, a role refresh: no identity provider claims) the roles copied
/// onto the app user at the last sign-in.
/// </summary>
/// <param name="options">The identity options.</param>
/// <param name="store">The app users.</param>
public sealed class ClaimsRoleSource(
    IOptionsMonitor<ModeratoIdentityOptions> options,
    IAppUserStore store
) : IRoleSource
{
    /// <inheritdoc/>
    public async ValueTask<IReadOnlyList<string>> GetRolesAsync(
        AppUserId user,
        string scheme,
        ClaimsPrincipal? signIn,
        CancellationToken ct)
    {
        var identity = options.CurrentValue;
        if (signIn is null || !identity.RoleSource.Schemes.Contains(scheme, StringComparer.Ordinal))
            return (await store.FindByIdAsync(user, ct).ConfigureAwait(false))?.Roles ?? [];

        return [.. signIn.FindAll(identity.RoleSource.ClaimType)
            .SelectMany(claim => identity.RoleMap.TryGetValue(claim.Value, out var roles) ? roles : [])
            .Distinct(StringComparer.Ordinal)];
    }
}
