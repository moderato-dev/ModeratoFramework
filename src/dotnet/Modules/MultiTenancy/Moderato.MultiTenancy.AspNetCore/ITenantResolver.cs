using Microsoft.AspNetCore.Http;

namespace Moderato.MultiTenancy.AspNetCore;

/// <summary>One way a request names its tenant (ADR-0064): the built-in ones on
/// <see cref="TenantResolutionBuilder"/>, or the app's own (<c>UseResolver&lt;T&gt;()</c>). Scoped. It only reads the
/// request: the framework looks the tenant up, refuses two resolvers that disagree and checks that the user belongs to
/// the tenant.</summary>
public interface ITenantResolver
{
    /// <summary>Whether the URL names the tenant (path, host name): then pages are checked too, before anything is
    /// served: 404 for an unknown tenant, a redirect after a rename.</summary>
    bool IsAddress => false;

    /// <summary>Reads what the request says about its tenant. Runs more than once per request, also before the user is
    /// known.</summary>
    /// <param name="context">The request.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    /// <returns>The tenant ID or slug as the request has it, or <see langword="null"/> when it names none.</returns>
    ValueTask<TenantReference?> ResolveAsync(HttpContext context, CancellationToken cancellationToken);
}
