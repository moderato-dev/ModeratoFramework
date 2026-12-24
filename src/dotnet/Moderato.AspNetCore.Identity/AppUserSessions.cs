using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Identity;

// Authentication runs before the request has its tenant: the app users are read and written in a scope of their own, in
// the tenant the session names.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class AppUserSessions(
    IServiceScopeFactory scopes,
    IOptions<TenantResolutionOptions> tenancy,
    IOptions<PermissionOptions> permissions
)
{
    /// <summary>The session of the login's app user, or <see langword="null"/> when the sign-in is refused.</summary>
    public async Task<ClaimsPrincipal?> SignInAsync(
        ClaimsPrincipal session,
        string scheme,
        UserLoginInfo login,
        string displayName,
        ClaimsPrincipal signIn,
        IReadOnlyList<string>? fixedRoles,
        CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        if (!await TryEnterTenantAsync(scope.ServiceProvider, session, ct))
            return null;

        var signedIn = await scope.ServiceProvider.GetRequiredService<AppUserSignIn>().SignInAsync(
            scheme,
            login,
            displayName,
            signIn,
            fixedRoles,
            ct);
        return signedIn is null
            ? null
            : SessionClaims.ForAppUser(
                session,
                signedIn.User.Id,
                signedIn.Permissions,
                permissions.Value.ClaimType);
    }

    /// <summary>The session with the roles of now, or <see langword="null"/> when the app user is gone or
    /// disabled.</summary>
    public async Task<ClaimsPrincipal?> RefreshAsync(ClaimsPrincipal session, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await TryEnterTenantAsync(scope.ServiceProvider, session, ct)
            ? await scope.ServiceProvider.GetRequiredService<AppUserSignIn>().RefreshAsync(session, ct)
            : null;
    }

    private async Task<bool> TryEnterTenantAsync(
        IServiceProvider services,
        ClaimsPrincipal session,
        CancellationToken ct)
    {
        if (services.GetService<TenantContextAccessor>() is not { } accessor
            || session.FindFirst(tenancy.Value.ClaimType)?.Value is not { } text)
            return true;

        if (!TenantId.TryParse(text, null, out var id)
            || await services.GetRequiredService<ITenantCatalog>().FindAsync(id, ct) is not { } tenant)
            return false;

        accessor.Set(tenant);
        return true;
    }
}
