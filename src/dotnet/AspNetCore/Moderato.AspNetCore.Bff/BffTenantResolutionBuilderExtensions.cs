using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Bff;

/// <summary>The session choice of the cookie BFF.</summary>
public static class BffTenantResolutionBuilderExtensions
{
    /// <summary>The tenant the browser signed in to last, or chose with <c>/bff/login?tenant=</c>. Clean URLs, but
    /// every tab is in the same tenant; a request that names one itself (path, header) wins. Needs
    /// <c>AddModeratoBff()</c>.</summary>
    /// <param name="tenants">The tenant resolvers of the app.</param>
    public static TenantResolutionBuilder UseSessionChoice(this TenantResolutionBuilder tenants)
    {
        ArgumentNullException.ThrowIfNull(tenants);

        tenants.Services.Configure<TenantResolutionOptions>(options => options.IsTenantInSession = true);
        return tenants.UseResolver<SessionTenantResolver>();
    }
}

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class SessionTenantResolver : ITenantResolver
{
    public ValueTask<TenantReference?> ResolveAsync(HttpContext context, CancellationToken cancellationToken) =>
        ValueTask.FromResult(
            context.User.Identity?.IsAuthenticated == true
            && context.Features.Get<BffBrowserSession>() is { } browser
            && TenantId.TryParse(browser.Session, null, out _)
                ? TenantReference.ById(browser.Session)
                : null);
}
