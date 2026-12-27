using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Bff;

// Going on in a tenant the user picks, for a page outside the app itself.
internal static class TenantChoice
{
    // A host name of its own per tenant, or a header only: the address the browser came to has decided already.
    public static bool IsPossible(HttpContext context) =>
        SessionTenants.IsMultiTenant(context)
        && (SessionTenants.IsTenantInSession(context)
            || context.RequestServices.GetRequiredService<IOptions<TenantResolutionOptions>>().Value.PathFormat
                is not null);

    // Those this browser is signed in to: a list of every tenant is not for everybody (ADR-0064).
    public static async Task<IReadOnlyList<TenantInfo>> SignedInToAsync(HttpContext context)
    {
        var services = context.RequestServices;
        var catalog = services.GetRequiredService<ITenantCatalog>();
        var found = new List<TenantInfo>();
        foreach (var session in await services.GetRequiredService<BffTicketStore>().SessionsAsync(
            context,
            context.RequestAborted))
        {
            if (TenantId.TryParse(session, null, out var id)
                && await catalog.FindAsync(id, context.RequestAborted) is { IsSuspended: false } tenant)
                found.Add(tenant);
        }

        return [.. found.OrderBy(tenant => tenant.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    // By ID, or by the readable name in its addresses.
    [SuppressMessage("Globalization", "CA1308", Justification = "A slug is lower case.")]
    public static async Task<TenantInfo?> FindAsync(HttpContext context, string? text)
    {
        var catalog = context.RequestServices.GetRequiredService<ITenantCatalog>();
        var name = text?.Trim();
        var tenant = TenantId.TryParse(name, null, out var id)
            ? await catalog.FindAsync(id, context.RequestAborted)
            : TenantSlug.TryParse(name?.ToLowerInvariant(), null, out var slug)
                ? await catalog.FindBySlugAsync(slug, context.RequestAborted)
                : null;
        return tenant is { IsSuspended: false } ? tenant : null;
    }

    // Signs in to the tenant when needed, then to returnUrl (without a tenant path) in it.
    public static async Task<string> LoginUrlAsync(HttpContext context, TenantInfo tenant, string returnUrl)
    {
        var root = context.Features.Get<TenantPathFeature>()?.RootPathBase ?? context.Request.PathBase;
        var login = string.Create(
            CultureInfo.InvariantCulture,
            $"{BffDefaults.LoginPath}?returnUrl={Uri.EscapeDataString(returnUrl)}&tenant={tenant.Id}");
        return root.ToUriComponent() + await SessionTenants.UrlInTenantAsync(context, tenant.Id, login);
    }
}
