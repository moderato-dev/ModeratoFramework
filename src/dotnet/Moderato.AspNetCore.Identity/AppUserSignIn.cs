using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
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
    KnownEmails knownEmails,
    IServiceProvider services,
    IOptionsMonitor<ModeratoIdentityOptions> options,
    IOptions<PermissionOptions> permissions,
    TimeProvider time
) : IAppUserPermissions
{
    // The BFF cookie refuses a sign-in without this mark: every session is an app user's.
    public const string SignedInItem = ".moderato.identity.app-user";

    public static void Mark(AuthenticationProperties properties) => properties.Items[SignedInItem] = "1";

    public async Task<SignInOutcome> SignInAsync(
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
        var user = await FindByLoginAsync(login, ct) ?? await ResolveAsync(login, signIn, ct);
        if (user is null
            && fixedRoles is null
            && await knownEmails.FindAsync(scheme, signIn, ct) is { } known)
        {
            if (known.Linking == KnownEmailLinking.Refuse)
            {
                await IdentitySecurityEvents.SignInFailedAsync(services, scheme, "email-known", tenant, user: null, ct);
                return new SignInOutcome { IsEmailKnown = true };
            }

            if (known.Linking != KnownEmailLinking.Automatic)
                return new SignInOutcome { Question = known };

            await store.AddLoginAsync(known.User!.Value, login, ct);
            user = await FindByLoginAsync(login, ct);
        }

        if (InvitationClaim.Of(signIn) is { } invitation)
        {
            // Refused whatever the sign-in policy says: who opens a used link must not get in without its roles.
            if (services.GetService<IAppUserInvitations>() is not { } invitations
                || !await invitations.AcceptAsync(invitation, signIn, login, displayName, user, ct))
            {
                await IdentitySecurityEvents.SignInFailedAsync(
                    services,
                    scheme,
                    "invitation-refused",
                    tenant,
                    user?.Id,
                    ct);
                return new SignInOutcome();
            }

            user = await FindByLoginAsync(login, ct);
        }

        user ??= await CreateAsync(scheme, login, displayName, signIn, isFirstAdmin, ct);
        if (user is not { IsEnabled: true })
        {
            await IdentitySecurityEvents.SignInFailedAsync(
                services,
                scheme,
                user is null ? "refused" : "disabled",
                tenant,
                user?.Id,
                ct);
            return new SignInOutcome();
        }

        await store.KeepProviderProfileAsync(user.Id, ProviderProfile.Of(signIn), ct);
        if (isFirstAdmin)
        {
            await firstAdmin!.ClaimAsync(user.Id, ct);
            user = await store.FindByIdAsync(user.Id, ct) ?? user;
        }

        user = fixedRoles is null
            ? await WithSourceRolesAsync(user, scheme, signIn, store.SetRolesAsync, ct)
            : await CopyRolesAsync(user, fixedRoles, store.SetRolesAsync, ct);
        return new SignInOutcome
        {
            SignedIn = new SignedIn(user, await rolePermissions.GetAsync(user.Roles, ct)),
        };
    }

    // signIn: what the provider or the directory says now; null: it was not asked.
    public async Task<ClaimsPrincipal?> RefreshAsync(
        ClaimsPrincipal session,
        ClaimsPrincipal? signIn,
        CancellationToken ct)
    {
        if (session.FindFirst(BffDefaults.SignInSchemeClaimType)?.Value is not { } scheme
            || !AppUserId.TryParse(
                session.FindFirst(SessionClaims.Subject)?.Value,
                CultureInfo.InvariantCulture,
                out var id)
            || await store.FindByIdAsync(id, ct) is not { IsEnabled: true } user)
            return null;

        var current = await CurrentAsync(user, scheme, signIn, ct);
        return SessionClaims.ForAppUser(
            session,
            current,
            await rolePermissions.GetAsync(current.Roles, ct),
            permissions.Value.ClaimType);
    }

    public async ValueTask<IReadOnlyList<string>> GetAsync(AppUser user, string scheme, CancellationToken ct) =>
        await rolePermissions.GetAsync((await CurrentAsync(user, scheme, signIn: null, ct)).Roles, ct);

    private async ValueTask<AppUser> CurrentAsync(
        AppUser user,
        string scheme,
        ClaimsPrincipal? signIn,
        CancellationToken ct) =>
        scheme == IdentityDefaults.PersonaScheme
            ? user
            : await WithSourceRolesAsync(user, scheme, signIn, store.RefreshRolesAsync, ct);

    private async Task<AppUser?> ResolveAsync(UserLoginInfo login, ClaimsPrincipal signIn, CancellationToken ct)
    {
        if (services.GetService<IAppUserResolver>() is not { } resolver
            || await resolver.ResolveAsync(login, signIn, ct) is not { } resolved
            || await store.FindByIdAsync(resolved, ct) is not { } existing)
            return null;

        if (!existing.IsEnabled)
            return existing;

        return await store.AddLoginAsync(existing.Id, login, ct) ? existing : await FindByLoginAsync(login, ct);
    }

    private async Task<AppUser?> CreateAsync(
        string scheme,
        UserLoginInfo login,
        string displayName,
        ClaimsPrincipal signIn,
        bool isFirstAdmin,
        CancellationToken ct)
    {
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
        SaveRoles save,
        CancellationToken ct) => roleSource switch
        {
            DatabaseRoleSource => user,
            ClaimsRoleSource claims when !claims.ReadsClaims(scheme, signIn) => user,
            _ => await SyncRolesAsync(user, await roleSource.GetRolesAsync(user.Id, scheme, signIn, ct), save, ct),
        };

    private async Task<AppUser> SyncRolesAsync(
        AppUser user,
        IReadOnlyList<string> roles,
        SaveRoles save,
        CancellationToken ct)
    {
        var synced = await CopyRolesAsync(user, roles, save, ct);
        await store.MarkRolesSyncedAsync(user.Id, ct);
        return synced;
    }

    private static async Task<AppUser> CopyRolesAsync(
        AppUser user,
        IReadOnlyList<string> roles,
        SaveRoles save,
        CancellationToken ct)
    {
        var normalized = Normalize(roles);
        if (normalized.SequenceEqual(user.Roles, StringComparer.Ordinal))
            return user;

        await save(user.Id, normalized, ct);
        return user with { Roles = normalized };
    }

    private delegate ValueTask SaveRoles(AppUserId user, IReadOnlyList<string> roles, CancellationToken ct);

    private static string[] Normalize(IEnumerable<string> roles) =>
        [.. roles.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
}

// Nothing: refused.
internal sealed record SignInOutcome
{
    public SignedIn? SignedIn { get; init; }

    // The person first proves that the user with this address is theirs.
    public KnownEmail? Question { get; init; }

    public bool IsEmailKnown { get; init; }
}

internal sealed record SignedIn(AppUser User, IReadOnlyList<string> Permissions);

internal static class SessionClaims
{
    public const string Subject = "sub";

    public static ClaimsPrincipal ForAppUser(
        ClaimsPrincipal session,
        AppUser user,
        IEnumerable<string> permissions,
        string permissionClaimType)
    {
        var identity = (ClaimsIdentity)session.Identity!;
        var claims = new List<Claim> { new(Subject, user.Id.ToString()) };
        claims.AddRange(
            identity.Claims
                .Where(claim => claim.Type != Subject
                    && claim.Type != permissionClaimType
                    && claim.Type != BffDefaults.RoleClaimType)
                .Select(claim => new Claim(claim.Type, claim.Value)));
        claims.AddRange(permissions.Select(permission => new Claim(permissionClaimType, permission)));
        claims.AddRange(user.Roles.Union(user.UnitRoles).Select(role => new Claim(BffDefaults.RoleClaimType, role)));
        return new ClaimsPrincipal(
            new ClaimsIdentity(claims, identity.AuthenticationType, identity.NameClaimType, identity.RoleClaimType));
    }

    public static bool AreSame(ClaimsPrincipal session, ClaimsPrincipal other) =>
        Ordered(session).SequenceEqual(Ordered(other));

    private static IEnumerable<(string Type, string Value)> Ordered(ClaimsPrincipal principal) =>
        principal.Claims.Select(claim => (claim.Type, claim.Value)).Order();
}
