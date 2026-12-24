using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Identity;

/// <summary>Roles from the sign-in's claims (<c>RoleSource:Kind = Claims</c>), mapped through <c>RoleMap</c> and
/// <c>ClaimMappings</c>: an unmapped value grants nothing. Without identity provider claims (another
/// scheme, a role refresh): the roles of the last sign-in.</summary>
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
        if (!ReadsClaims(scheme, signIn))
            return (await store.FindByIdAsync(user, ct).ConfigureAwait(false))?.Roles ?? [];

        var identity = options.CurrentValue;
        return [.. signIn.FindAll(identity.RoleSource.ClaimType)
            .SelectMany(claim => identity.RoleMap.TryGetValue(claim.Value, out var roles) ? roles : [])
            .Concat(identity.ClaimMappings
                .Where(mapping => signIn.HasClaim(mapping.ClaimType, mapping.Value))
                .Select(mapping => mapping.Role))
            .Distinct(StringComparer.Ordinal)];
    }

    internal bool ReadsClaims(string scheme, [NotNullWhen(true)] ClaimsPrincipal? signIn) =>
        signIn is not null && options.CurrentValue.RoleSource.Schemes.Contains(scheme, StringComparer.Ordinal);
}
