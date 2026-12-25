using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Bff;

// Which session of the browser belongs to which tenant (ADR-0064).
internal static class SessionTenants
{
    private const string NoTenant = "-";
    private const string InvalidTenant = "invalid";
    private const string RequestItem = "Moderato.Bff.RequestTenant";

    // In the ticket: the provider named the tenants of this user, at the sign-in or at a later check.
    private const string NamedByProviderItem = ".moderato.bff.tenants-named";

    public static bool IsMultiTenant(HttpContext context) =>
        context.RequestServices.GetService<TenantLinks>() is not null;

    // The browser session decides the tenant of a request that names none itself.
    public static bool IsTenantInSession(HttpContext context) => Options(context).IsTenantInSession;

    // The session or the address of the page decides the tenant of every call the page makes.
    public static bool IsTenantOfPage(HttpContext context) =>
        IsTenantInSession(context)
        || context.RequestServices.GetServices<ITenantResolver>().Any(resolver => resolver.IsAddress);

    public static string NameOf(TenantId? tenant) => tenant?.ToString() ?? NoTenant;

    public static string NameOf(HttpContext context, ClaimsPrincipal session)
    {
        if (!IsMultiTenant(context) || session.FindFirst(ClaimType(context))?.Value is not { } text)
            return NoTenant;

        return TenantId.TryParse(text, null, out var tenant) ? NameOf(tenant) : InvalidTenant;
    }

    public static async ValueTask<string> NameOfRequestAsync(
        HttpContext context,
        string chosen,
        CancellationToken ct)
    {
        if (!IsMultiTenant(context))
            return chosen;

        var named = await NamedByRequestAsync(context, ct);
        if (named.ProblemCode is not null)
            return InvalidTenant;

        return named.Tenant is { } tenant ? NameOf(tenant.Id) : IsTenantInSession(context) ? chosen : NoTenant;
    }

    public static async ValueTask<TenantInfo?> TenantOfRequestAsync(HttpContext context, CancellationToken ct) =>
        IsMultiTenant(context) ? (await NamedByRequestAsync(context, ct)).Tenant : null;

    public static TenantId? RequestedIn(AuthenticationProperties? properties) =>
        properties?.Items.TryGetValue(BffDefaults.RequestedTenantItem, out var text) == true
        && TenantId.TryParse(text, null, out var tenant)
            ? tenant
            : null;

    // The requested tenant when the identity provider names it, its first one when none was requested.
    public static bool TryChoose(IEnumerable<string> tenants, TenantId? requested, out string? tenant)
    {
        tenant = requested is null
            ? tenants.FirstOrDefault()
            : tenants.FirstOrDefault(text => TenantId.TryParse(text, null, out var id) && id == requested);
        return requested is null || tenant is not null;
    }

    // The app knows its members itself when the identity provider knows no tenants.
    public static async ValueTask<bool> IsMemberAsync(
        HttpContext context,
        ClaimsPrincipal idToken,
        string scheme,
        TenantId? tenant) =>
        tenant is { } id
        && context.RequestServices.GetService<ITenantMembership>() is { } membership
        && await membership.IsMemberAsync(idToken, scheme, id, context.RequestAborted);

    // The tenants in the ID token. The session remembers that there were any.
    public static IReadOnlyList<string> NamedByProvider(
        ClaimsPrincipal idToken,
        AuthenticationProperties properties,
        BffOptions bff)
    {
        var named = idToken.FindAll(bff.TenantClaimType).Select(claim => claim.Value).ToList();
        if (named.Count > 0)
            properties.Items[NamedByProviderItem] = "1";
        return named;
    }

    // A provider that names tenants decides at every check, as at the sign-in. One that named them and now names none
    // took the user out of the last one: only the app itself can still know the user as a member.
    public static async ValueTask<bool> IsStillInAsync(
        HttpContext context,
        ClaimsPrincipal session,
        ClaimsPrincipal signIn,
        AuthenticationProperties properties,
        BffOptions bff)
    {
        if (!IsMultiTenant(context) || TenantOf(context, session) is not { } tenant)
            return true;

        var named = NamedByProvider(signIn, properties, bff);
        if (named.Count > 0)
            return TryChoose(named, tenant, out _);

        return !properties.Items.ContainsKey(NamedByProviderItem)
            || await IsMemberAsync(context, signIn, BffDefaults.OpenIdConnectScheme, tenant);
    }

    // To where a sign-in goes back: in an app with the tenant in the path, the same page of that tenant.
    public static ValueTask<string> UrlInTenantAsync(HttpContext context, TenantId? tenant, string localUrl) =>
        tenant is { } id && context.RequestServices.GetService<TenantLinks>() is { } links
            ? links.PathOfAsync(id, localUrl, context.RequestAborted)
            : ValueTask.FromResult(localUrl);

    // A request without a tenant, in an app with the tenant in the path: the same page in the one tenant this browser
    // is signed in to. Null with several: only the user knows which.
    public static async ValueTask<string?> UrlInOpenTenantAsync(HttpContext context, string localUrl)
    {
        if (!IsMultiTenant(context)
            || Options(context).PathFormat is null
            || await TenantOfRequestAsync(context, context.RequestAborted) is not null)
            return null;

        var catalog = context.RequestServices.GetRequiredService<ITenantCatalog>();
        TenantId? open = null;
        foreach (var session in await context.RequestServices.GetRequiredService<BffTicketStore>().SessionsAsync(
            context,
            context.RequestAborted))
        {
            if (!TenantId.TryParse(session, null, out var id)
                || await catalog.FindAsync(id, context.RequestAborted) is not { IsSuspended: false })
                continue;

            if (open is not null)
                return null;

            open = id;
        }

        return open is null ? null : await UrlInTenantAsync(context, open, localUrl);
    }

    public static TenantId? TenantOf(HttpContext context, ClaimsPrincipal? session) =>
        TenantId.TryParse(session?.FindFirst(ClaimType(context))?.Value, null, out var tenant) ? tenant : null;

    // The first answer counts: once the user is signed in, the session names a tenant too.
    private static async ValueTask<RequestTenant> NamedByRequestAsync(HttpContext context, CancellationToken ct)
    {
        if (context.Items[RequestItem] is RequestTenant known)
            return known;

        var named = await context.RequestServices.GetRequiredService<RequestTenantFinder>().FindAsync(context, ct);
        context.Items[RequestItem] = named;
        return named;
    }

    private static string ClaimType(HttpContext context) => Options(context).ClaimType;

    private static TenantResolutionOptions Options(HttpContext context) =>
        context.RequestServices.GetRequiredService<IOptions<TenantResolutionOptions>>().Value;
}
