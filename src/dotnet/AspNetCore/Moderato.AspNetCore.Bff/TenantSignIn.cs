using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Bff;

// The last part of a sign-in outside the callback of a provider (local, Windows, a linked login): the session, unless
// the tenant refuses the user.
internal static class TenantSignIn
{
    // Returns the page to go to.
    public static async Task<string> SignInAsync(
        HttpContext context,
        ClaimsPrincipal session,
        TenantId? requested,
        string target,
        AuthenticationProperties? properties = null)
    {
        var scheme = session.FindFirst(BffDefaults.SignInSchemeClaimType)?.Value ?? "";
        var userId = session.FindFirst(BffClaims.Subject)?.Value;
        if (requested is not null && SessionTenants.NameOf(context, session) != SessionTenants.NameOf(requested))
        {
            await BffSecurityEvents.TenantRefusedAsync(
                context,
                scheme,
                BffSecurityEvents.OtherTenant,
                requested,
                userId);
            return await SessionTenants.UrlInTenantAsync(context, requested, BffDefaults.TenantNoAccessPath);
        }

        var tenant = SessionTenants.TenantOf(context, session);
        if (await TenantPages.IsSuspendedAsync(context, session))
        {
            await BffSecurityEvents.TenantRefusedAsync(
                context,
                scheme,
                BffSecurityEvents.TenantSuspended,
                tenant,
                userId);
            return await SessionTenants.UrlInTenantAsync(context, tenant, BffDefaults.TenantSuspendedPath);
        }

        await context.SignInAsync(
            BffDefaults.CookieScheme,
            session,
            ScreenLock.Mark(properties ?? new AuthenticationProperties(), target));
        return await SessionTenants.UrlInTenantAsync(context, tenant, target);
    }
}
