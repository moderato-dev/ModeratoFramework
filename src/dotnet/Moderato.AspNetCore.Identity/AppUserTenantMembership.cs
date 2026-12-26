using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Identity;

// An open sign-in policy makes nobody a member: the tenant in the URL is the visitor's own choice.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class AppUserTenantMembership(
    IServiceScopeFactory scopes
) : ITenantMembership
{
    public async ValueTask<bool> IsMemberAsync(
        ClaimsPrincipal signIn,
        string scheme,
        TenantId tenant,
        CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        if (services.GetService<TenantContextAccessor>() is not { } accessor
            || await services.GetRequiredService<ITenantCatalog>().FindAsync(tenant, ct) is not { } known)
            return false;

        accessor.Set(known);
        var store = services.GetRequiredService<IAppUserStore>();
        if (!store.HasUsersPerTenant || OpenIdConnectLogin.Of(signIn, scheme, displayName: null) is not { } login)
            return false;

        return await store.FindByLoginAsync(login.LoginProvider, login.ProviderKey, ct) is not null
            // Verified only: a made-up address does not tell who is a user of the tenant.
            || (ProviderProfile.Of(signIn).IsEmailVerified
                && await services.GetRequiredService<KnownEmails>().FindAsync(scheme, signIn, ct) is not null)
            || (services.GetService<IFirstTenantAdmin>() is { } firstAdmin
                && await firstAdmin.IsNamedAsync(signIn, ct))
            || (InvitationClaim.Of(signIn) is { } invitation
                && services.GetService<IAppUserInvitations>() is { } invitations
                && await invitations.CanAcceptAsync(invitation, signIn, ct));
    }
}
