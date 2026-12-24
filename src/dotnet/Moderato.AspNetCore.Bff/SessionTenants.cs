using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Bff;

// Which session of the browser belongs to which tenant (ADR-0064).
internal static class SessionTenants
{
    private const string NoTenant = "-";
    private const string InvalidTenant = "invalid";

    public static bool IsMultiTenant(HttpContext context) => Resolver(context) is not null;

    // The tenant is a claim of the session: a request names none itself.
    public static bool IsTenantInSession(HttpContext context) => Resolver(context) is ClaimTenantResolver;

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
        CancellationToken ct) =>
        await TenantOfRequestAsync(context, ct) is { } tenant
            ? NameOf(tenant)
            : !IsMultiTenant(context) || IsTenantInSession(context) ? chosen : NoTenant;

    public static async ValueTask<TenantId?> TenantOfRequestAsync(HttpContext context, CancellationToken ct) =>
        !IsTenantInSession(context)
        && Resolver(context) is { } resolver
        && TenantId.TryParse(await resolver.ResolveAsync(context, ct), null, out var tenant)
            ? tenant
            : null;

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

    private static string ClaimType(HttpContext context) =>
        context.RequestServices.GetRequiredService<IOptions<TenantResolutionOptions>>().Value.ClaimType;

    private static ITenantResolver? Resolver(HttpContext context) =>
        context.RequestServices.GetService<ITenantResolver>();
}
