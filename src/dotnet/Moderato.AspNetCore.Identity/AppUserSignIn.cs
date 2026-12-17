using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;

namespace Moderato.AspNetCore.Identity;

/// <summary>
/// Every sign-in scheme's way to the session (ADR-0036): login → app user (known, resolved, or created by the sign-in policy),
/// roles from the role source (copied onto the app user), permissions from the role providers; and the role refresh.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection, authentication or System.Text.Json.")]
internal sealed class AppUserSignIn(
    IAppUserStore store,
    IRoleSource roleSource,
    IEnumerable<IRoleProvider> roleProviders,
    IServiceProvider services,
    IOptionsMonitor<ModeratoIdentityOptions> options,
    IOptions<PermissionOptions> permissions,
    TimeProvider time)
{
    /// <summary>The app user of a sign-in, or <see langword="null"/> when refused (policy, disabled app user).</summary>
    /// <param name="scheme">The sign-in scheme.</param>
    /// <param name="login">The login.</param>
    /// <param name="displayName">The name of a new app user.</param>
    /// <param name="signIn">The scheme's principal.</param>
    /// <param name="fixedRoles">Roles that bypass the role source (personas).</param>
    /// <param name="ct">The cancellation token.</param>
    public async Task<SignedIn?> SignInAsync(string scheme, UserLoginInfo login, string displayName, ClaimsPrincipal signIn, IReadOnlyList<string>? fixedRoles, CancellationToken ct)
    {
        var principal = new ClaimsPrincipal(signIn.Identities);
        principal.AddIdentity(new ClaimsIdentity([new Claim(BffDefaults.SignInSchemeClaimType, scheme)]));

        var user = await store.FindByLoginAsync(login.LoginProvider, login.ProviderKey, ct) ?? await ResolveOrCreateAsync(scheme, login, displayName, principal, ct);
        if (user is not { IsEnabled: true })
            return null;

        user = await CopyRolesAsync(user, fixedRoles ?? await roleSource.GetRolesAsync(user.Id, principal, ct), ct);
        return new SignedIn(user, await PermissionsAsync(user.Roles, ct));
    }

    /// <summary>The refreshed session principal, or <see langword="null"/> when the app user is gone or disabled (the session ends).</summary>
    /// <param name="session">The session's principal.</param>
    /// <param name="ct">The cancellation token.</param>
    public async Task<ClaimsPrincipal?> RefreshAsync(ClaimsPrincipal session, CancellationToken ct)
    {
        if (!AppUserId.TryParse(session.FindFirst(SessionClaims.Subject)?.Value, out var id) || await store.FindByIdAsync(id, ct) is not { IsEnabled: true } user)
            return null;

        if (session.FindFirst(BffDefaults.SignInSchemeClaimType)?.Value != IdentityDefaults.PersonaScheme)
            user = await CopyRolesAsync(user, await roleSource.GetRolesAsync(user.Id, session, ct), ct);
        return SessionClaims.ForAppUser(session, user.Id, await PermissionsAsync(user.Roles, ct), permissions.Value.ClaimType);
    }

    /// <summary>The session principal for <paramref name="signedIn"/>, from the scheme's session claims (name, session id, tenant, ...).</summary>
    /// <param name="session">The session claims without app user and permissions.</param>
    /// <param name="signedIn">The signed-in app user.</param>
    public ClaimsPrincipal SessionFor(ClaimsPrincipal session, SignedIn signedIn) =>
        SessionClaims.ForAppUser(session, signedIn.User.Id, signedIn.Permissions, permissions.Value.ClaimType);

    private async Task<AppUser?> ResolveOrCreateAsync(string scheme, UserLoginInfo login, string displayName, ClaimsPrincipal signIn, CancellationToken ct)
    {
        if (services.GetService<IAppUserResolver>() is { } resolver
            && await resolver.ResolveAsync(login, signIn, ct) is { } resolved
            && await store.FindByIdAsync(resolved, ct) is { } existing)
        {
            await store.AddLoginAsync(existing.Id, login, ct);
            return existing;
        }

        var policy = services.GetKeyedService<ISignInPolicy>(scheme) ?? new ConfiguredSignInPolicy(options.CurrentValue.SchemeOptions(scheme));
        var decision = await policy.DecideAsync(login, signIn, ct);
        if (!decision.IsAllowed)
            return null;

        var user = new AppUser(AppUserId.New(time), displayName) { Roles = Normalize(decision.Roles) };
        await store.CreateAsync(user, ct);
        await store.AddLoginAsync(user.Id, login, ct);
        return user;
    }

    private async Task<AppUser> CopyRolesAsync(AppUser user, IReadOnlyList<string> roles, CancellationToken ct)
    {
        var normalized = Normalize(roles);
        if (normalized.SequenceEqual(user.Roles, StringComparer.Ordinal))
            return user;

        var changed = user with { Roles = normalized };
        await store.UpdateAsync(changed, ct);
        return changed;
    }

    private async Task<IReadOnlyList<string>> PermissionsAsync(IReadOnlyList<string> roles, CancellationToken ct)
    {
        var granted = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var role in roles)
        {
            foreach (var provider in roleProviders)
                granted.UnionWith(await provider.GetPermissionsAsync(role, ct));
        }

        return [.. granted];
    }

    private static string[] Normalize(IEnumerable<string> roles) => [.. roles.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
}

/// <summary>A signed-in app user and the permissions of its roles.</summary>
/// <param name="User">The app user.</param>
/// <param name="Permissions">The permissions, ordered.</param>
internal sealed record SignedIn(AppUser User, IReadOnlyList<string> Permissions);

/// <summary>The session's claims with the app user id as <c>sub</c> and the permissions of its roles.</summary>
internal static class SessionClaims
{
    public const string Subject = "sub";

    public static ClaimsPrincipal ForAppUser(ClaimsPrincipal session, AppUserId user, IEnumerable<string> permissions, string permissionClaimType)
    {
        var identity = (ClaimsIdentity)session.Identity!;
        var claims = new List<Claim> { new(Subject, user.ToString()) };
        claims.AddRange(identity.Claims.Where(claim => claim.Type != Subject && claim.Type != permissionClaimType).Select(claim => new Claim(claim.Type, claim.Value)));
        claims.AddRange(permissions.Select(permission => new Claim(permissionClaimType, permission)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, identity.AuthenticationType, identity.NameClaimType, identity.RoleClaimType));
    }
}
