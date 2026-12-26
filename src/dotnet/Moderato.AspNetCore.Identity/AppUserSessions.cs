using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.Context;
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
    public async Task<SessionOutcome> SignInAsync(
        ClaimsPrincipal session,
        string scheme,
        UserLoginInfo login,
        string displayName,
        ClaimsPrincipal signIn,
        IReadOnlyList<string>? fixedRoles,
        CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        SetOrigin(scope.ServiceProvider, sessionId: null);   // a refused sign-in has no session
        if (!await TryEnterTenantAsync(scope.ServiceProvider, session, ct))
        {
            await IdentitySecurityEvents.SignInFailedAsync(
                scope.ServiceProvider,
                scheme,
                "unknown-tenant",
                tenant: null,
                user: null,
                ct);
            return new SessionOutcome();
        }

        var outcome = await scope.ServiceProvider.GetRequiredService<AppUserSignIn>().SignInAsync(
            scheme,
            login,
            displayName,
            signIn,
            TenantOf(session),
            fixedRoles,
            ct);
        return new SessionOutcome
        {
            Session = outcome.SignedIn is { } signedIn
                ? SessionClaims.ForAppUser(
                    session,
                    signedIn.User.Id,
                    signedIn.Permissions,
                    permissions.Value.ClaimType)
                : null,
            Question = outcome.Question,
            IsEmailKnown = outcome.IsEmailKnown,
        };
    }

    // Null: the app user is gone or disabled.
    public async Task<ClaimsPrincipal?> RefreshAsync(
        ClaimsPrincipal session,
        ClaimsPrincipal? signIn,
        CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        SetOrigin(scope.ServiceProvider, session.FindFirst(BffDefaults.SessionIdClaimType)?.Value);
        return await TryEnterTenantAsync(scope.ServiceProvider, session, ct)
            ? await scope.ServiceProvider.GetRequiredService<AppUserSignIn>().RefreshAsync(session, signIn, ct)
            : null;
    }

    // User: who does it, for the audit; null: nobody is signed in yet.
    public async Task<TResult> InTenantAsync<TResult>(
        TenantId? tenant,
        AppUserId? user,
        string? sessionId,
        Func<IServiceProvider, Task<TResult>> work,
        CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        SetOrigin(services, sessionId);
        if (tenant is { } id)
        {
            services.GetRequiredService<TenantContextAccessor>().Set(
                await services.GetRequiredService<ITenantCatalog>().FindAsync(id, ct)
                    ?? throw new InvalidOperationException($"Tenant {id} does not exist."));
        }

        if (user is { } known)
            services.GetService<CurrentUserAccessor>()?.Set(known.ToString());
        return await work(services);
    }

    private static void SetOrigin(IServiceProvider services, string? sessionId) =>
        services.GetRequiredService<CurrentOriginAccessor>().Set(
            new WorkOrigin { Channel = WorkChannels.Web, SessionId = sessionId });

    // The session's: an ID token can name several tenants.
    private TenantId? TenantOf(ClaimsPrincipal session) =>
        TenantId.TryParse(session.FindFirst(tenancy.Value.ClaimType)?.Value, null, out var tenant) ? tenant : null;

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

// Nothing: the sign-in is refused.
internal sealed record SessionOutcome
{
    public ClaimsPrincipal? Session { get; init; }

    public KnownEmail? Question { get; init; }

    public bool IsEmailKnown { get; init; }
}
