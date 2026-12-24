using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Context;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Identity;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection, authentication or System.Text.Json.")]
internal sealed class AppUserSignIn(
    IAppUserStore store,
    IRoleSource roleSource,
    IRolePermissions rolePermissions,
    IServiceProvider services,
    IOptionsMonitor<ModeratoIdentityOptions> options,
    IOptions<PermissionOptions> permissions,
    TimeProvider time
)
{
    // The BFF cookie refuses a sign-in without this mark: every session is an app user's.
    public const string SignedInItem = ".moderato.identity.app-user";

    public static void Mark(AuthenticationProperties properties) => properties.Items[SignedInItem] = "1";

    public async Task<SignedIn?> SignInAsync(
        string scheme,
        UserLoginInfo login,
        string displayName,
        ClaimsPrincipal signIn,
        TenantId? tenant,
        IReadOnlyList<string>? fixedRoles,
        CancellationToken ct)
    {
        var firstAdmin = fixedRoles is null ? services.GetService<IFirstTenantAdmin>() : null;
        var isFirstAdmin = firstAdmin is not null && await firstAdmin.IsNamedAsync(signIn, ct);
        var user = await FindByLoginAsync(login, ct)
            ?? await ResolveOrCreateAsync(scheme, login, displayName, signIn, isFirstAdmin, ct);
        if (user is not { IsEnabled: true })
        {
            await RecordAsync(new SecurityEvent(SecurityEventKeys.SignInFailed)
            {
                AccountUserId = user?.Id.ToString(),
                TenantId = tenant?.Value,
                Channel = WorkChannels.Web,
                Parameters = new Dictionary<string, AuditValue>
                {
                    ["scheme"] = scheme,
                    ["reason"] = user is null ? "refused" : "disabled",
                },
            }, ct);
            return null;
        }

        if (isFirstAdmin)
        {
            await firstAdmin!.ClaimAsync(user.Id, ct);
            user = await store.FindByIdAsync(user.Id, ct) ?? user;
        }

        user = fixedRoles is null
            ? await WithSourceRolesAsync(user, scheme, signIn, ct)
            : await CopyRolesAsync(user, fixedRoles, ct);
        return new SignedIn(user, await rolePermissions.GetAsync(user.Roles, ct));
    }

    public async Task<ClaimsPrincipal?> RefreshAsync(ClaimsPrincipal session, CancellationToken ct)
    {
        if (session.FindFirst(BffDefaults.SignInSchemeClaimType)?.Value is not { } scheme
            || !AppUserId.TryParse(
                session.FindFirst(SessionClaims.Subject)?.Value,
                CultureInfo.InvariantCulture,
                out var id)
            || await store.FindByIdAsync(id, ct) is not { IsEnabled: true } user)
            return null;

        if (scheme != IdentityDefaults.PersonaScheme)
            user = await WithSourceRolesAsync(user, scheme, null, ct);
        return SessionClaims.ForAppUser(
            session,
            user.Id,
            await rolePermissions.GetAsync(user.Roles, ct),
            permissions.Value.ClaimType);
    }

    private async Task<AppUser?> ResolveOrCreateAsync(
        string scheme,
        UserLoginInfo login,
        string displayName,
        ClaimsPrincipal signIn,
        bool isFirstAdmin,
        CancellationToken ct)
    {
        if (services.GetService<IAppUserResolver>() is { } resolver
            && await resolver.ResolveAsync(login, signIn, ct) is { } resolved
            && await store.FindByIdAsync(resolved, ct) is { } existing)
        {
            if (!existing.IsEnabled)
                return existing;

            return await store.AddLoginAsync(existing.Id, login, ct) ? existing : await FindByLoginAsync(login, ct);
        }

        var policy = services.GetKeyedService<ISignInPolicy>(scheme) ?? new ConfiguredSignInPolicy(
            options.CurrentValue.SchemeOptions(scheme));
        var decision = await policy.DecideAsync(login, signIn, ct);
        if (!decision.IsAllowed && !isFirstAdmin)
            return null;

        // Read back: a concurrent first sign-in may have created the app user, and the store may add default roles.
        var user = new AppUser(AppUserId.New(time), displayName) { Roles = Normalize(decision.Roles) };
        await store.CreateAsync(user, login, ct);
        return await FindByLoginAsync(login, ct);
    }

    private ValueTask<AppUser?> FindByLoginAsync(UserLoginInfo login, CancellationToken ct) =>
        store.FindByLoginAsync(login.LoginProvider, login.ProviderKey, ct);

    // Stored roles are never written back: that would undo a change an admin makes at the same moment.
    private async Task<AppUser> WithSourceRolesAsync(
        AppUser user,
        string scheme,
        ClaimsPrincipal? signIn,
        CancellationToken ct) => roleSource switch
        {
            DatabaseRoleSource => user,
            ClaimsRoleSource claims when !claims.ReadsClaims(scheme, signIn) => user,
            _ => await CopyRolesAsync(user, await roleSource.GetRolesAsync(user.Id, scheme, signIn, ct), ct),
        };

    private async Task<AppUser> CopyRolesAsync(AppUser user, IReadOnlyList<string> roles, CancellationToken ct)
    {
        var normalized = Normalize(roles);
        if (normalized.SequenceEqual(user.Roles, StringComparer.Ordinal))
            return user;

        await store.SetRolesAsync(user.Id, normalized, ct);
        return user with { Roles = normalized };
    }

    // Without an ISecurityEventRecorder (the identity module's) nothing is recorded.
    private Task RecordAsync(SecurityEvent securityEvent, CancellationToken ct) =>
        services.GetService<ISecurityEventRecorder>() is { } recorder
            ? recorder.RecordAsync(securityEvent, ct)
            : Task.CompletedTask;

    private static string[] Normalize(IEnumerable<string> roles) =>
        [.. roles.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
}

internal sealed record SignedIn(AppUser User, IReadOnlyList<string> Permissions);

internal static class SessionClaims
{
    public const string Subject = "sub";

    public static ClaimsPrincipal ForAppUser(
        ClaimsPrincipal session,
        AppUserId user,
        IEnumerable<string> permissions,
        string permissionClaimType)
    {
        var identity = (ClaimsIdentity)session.Identity!;
        var claims = new List<Claim> { new(Subject, user.ToString()) };
        claims.AddRange(
            identity.Claims.Where(claim => claim.Type != Subject && claim.Type != permissionClaimType).Select(
                claim => new Claim(claim.Type, claim.Value)));
        claims.AddRange(permissions.Select(permission => new Claim(permissionClaimType, permission)));
        return new ClaimsPrincipal(
            new ClaimsIdentity(claims, identity.AuthenticationType, identity.NameClaimType, identity.RoleClaimType));
    }

    public static bool AreSame(ClaimsPrincipal session, ClaimsPrincipal other) =>
        Ordered(session).SequenceEqual(Ordered(other));

    private static IEnumerable<(string Type, string Value)> Ordered(ClaimsPrincipal principal) =>
        principal.Claims.Select(claim => (claim.Type, claim.Value)).Order();
}
