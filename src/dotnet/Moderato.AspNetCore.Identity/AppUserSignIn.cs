using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.MultiTenancy;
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
    IEnumerable<IRoleProvider> roleProviders,
    IServiceProvider services,
    IOptionsMonitor<ModeratoIdentityOptions> options,
    IOptions<PermissionOptions> permissions,
    IOptions<TenantResolutionOptions> tenancy,
    IOptions<BffOptions> bff,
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
        IReadOnlyList<string>? fixedRoles,
        CancellationToken ct)
    {
        var user = await store.FindByLoginAsync(
            login.LoginProvider,
            login.ProviderKey,
            ct) ?? await ResolveOrCreateAsync(scheme, login, displayName, signIn, ct);
        var tenantId = TenantOf(signIn);
        if (user is not { IsEnabled: true })
        {
            await RecordAsync(new SecurityEvent(SecurityEventKeys.SignInFailed)
            {
                AccountUserId = user?.Id.ToString(),
                TenantId = tenantId,
                Channel = WorkChannels.Web,
                Parameters = new Dictionary<string, AuditValue>
                {
                    ["scheme"] = scheme,
                    ["reason"] = user is null ? "refused" : "disabled",
                },
            }, ct);
            return null;
        }

        user = await CopyRolesAsync(
            user,
            tenantId,
            fixedRoles ?? await roleSource.GetRolesAsync(user.Id, scheme, signIn, ct),
            ct);
        return new SignedIn(user, await PermissionsAsync(user.Roles, ct));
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
            user = await CopyRolesAsync(
                user,
                TenantOf(session),
                await roleSource.GetRolesAsync(user.Id, scheme, null, ct),
                ct);
        return SessionClaims.ForAppUser(
            session,
            user.Id,
            await PermissionsAsync(user.Roles, ct),
            permissions.Value.ClaimType);
    }

    public ClaimsPrincipal SessionFor(ClaimsPrincipal session, SignedIn signedIn) =>
        SessionClaims.ForAppUser(session, signedIn.User.Id, signedIn.Permissions, permissions.Value.ClaimType);

    private async Task<AppUser?> ResolveOrCreateAsync(
        string scheme,
        UserLoginInfo login,
        string displayName,
        ClaimsPrincipal signIn,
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
        if (!decision.IsAllowed)
            return null;

        // A concurrent first sign-in of the same login may have created its app user first: then that one signs in.
        var user = new AppUser(AppUserId.New(time), displayName) { Roles = Normalize(decision.Roles) };
        if (!await store.CreateAsync(user, login, ct))
            return await FindByLoginAsync(login, ct);

        if (user.Roles.Count > 0)
            await RolesChangedAsync(user.Id, TenantOf(signIn), [], user.Roles, ct);
        return user;
    }

    private ValueTask<AppUser?> FindByLoginAsync(UserLoginInfo login, CancellationToken ct) =>
        store.FindByLoginAsync(login.LoginProvider, login.ProviderKey, ct);

    private async Task<AppUser> CopyRolesAsync(
        AppUser user,
        Guid? tenantId,
        IReadOnlyList<string> roles,
        CancellationToken ct)
    {
        var normalized = Normalize(roles);
        if (normalized.SequenceEqual(user.Roles, StringComparer.Ordinal))
            return user;

        var changed = user with { Roles = normalized };
        await store.UpdateAsync(changed, ct);
        await RolesChangedAsync(user.Id, tenantId, user.Roles, normalized, ct);
        return changed;
    }

    private Task RolesChangedAsync(
        AppUserId user,
        Guid? tenantId,
        IReadOnlyList<string> before,
        IReadOnlyList<string> after,
        CancellationToken ct) =>
        RecordAsync(new SecurityEvent(SecurityEventKeys.RolesChanged)
        {
            AccountUserId = user.ToString(),
            TenantId = tenantId,
            Channel = WorkChannels.Web,
            Parameters = new Dictionary<string, AuditValue>
            {
                ["added"] = string.Join(", ", after.Except(before, StringComparer.Ordinal)),
                ["removed"] = string.Join(", ", before.Except(after, StringComparer.Ordinal)),
            },
        }, ct);

    // Without an ISecurityEventRecorder (the identity module's) nothing is recorded.
    private Task RecordAsync(SecurityEvent securityEvent, CancellationToken ct) =>
        services.GetService<ISecurityEventRecorder>() is { } recorder
            ? recorder.RecordAsync(securityEvent, ct)
            : Task.CompletedTask;

    // The ID token has the provider's claim type, a session or persona the app's.
    private Guid? TenantOf(ClaimsPrincipal user) =>
        TenantId.TryParse(
            (user.FindFirst(tenancy.Value.ClaimType) ?? user.FindFirst(bff.Value.TenantClaimType))?.Value,
            null,
            out var tenant)
            ? tenant.Value
            : null;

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
