using System.Security.Claims;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;

namespace Moderato.AspNetCore.Identity;

/// <summary>
/// Roles from the sign-in's claims (<c>RoleSource:Kind = Claims</c>): the <c>RoleSource:ClaimType</c> values of a sign-in through
/// a scheme in <c>RoleSource:Schemes</c>, mapped through <c>RoleMap</c> (unmapped values grant nothing). Otherwise (a sign-in
/// through another scheme, a role refresh: no identity provider claims) the roles copied onto the app user at the last sign-in.
/// </summary>
/// <param name="options">The identity options.</param>
/// <param name="store">The app users.</param>
public sealed class ClaimsRoleSource(IOptionsMonitor<ModeratoIdentityOptions> options, IAppUserStore store) : IRoleSource
{
    /// <inheritdoc/>
    public async ValueTask<IReadOnlyList<string>> GetRolesAsync(AppUserId user, ClaimsPrincipal signIn, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(signIn);
        var identity = options.CurrentValue;
        var scheme = signIn.FindFirst(BffDefaults.SignInSchemeClaimType)?.Value;
        var isListedSignIn = !signIn.HasClaim(claim => claim.Type == BffDefaults.SessionIdClaimType)
            && scheme is not null && identity.RoleSource.Schemes.Contains(scheme, StringComparer.Ordinal);
        if (!isListedSignIn)
            return (await store.FindByIdAsync(user, ct).ConfigureAwait(false))?.Roles ?? [];

        return [.. signIn.FindAll(identity.RoleSource.ClaimType)
            .SelectMany(claim => identity.RoleMap.TryGetValue(claim.Value, out var roles) ? roles : [])
            .Distinct(StringComparer.Ordinal)];
    }
}
