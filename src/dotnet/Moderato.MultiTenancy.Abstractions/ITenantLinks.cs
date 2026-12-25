using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy.Abstractions;

/// <summary>Links into a tenant from outside a request of that tenant: a mail, a push, a job. Registered with the
/// tenant resolution of the app (<c>AddModeratoTenantResolution</c>); absent in an app without tenants.</summary>
public interface ITenantLinks
{
    /// <summary><c>/orders</c> → <c>/t/acme/orders</c> when a path names the tenant; else unchanged.</summary>
    /// <param name="tenant">The tenant; unchanged for one the app does not know.</param>
    /// <param name="localPath">A path of the app, with or without a query.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    ValueTask<string> PathOfAsync(TenantId tenant, string localPath, CancellationToken cancellationToken);

    /// <summary>The whole address: the path of the tenant, or its subdomain when the app names tenants so.</summary>
    /// <param name="tenant">The tenant; unchanged for one the app does not know.</param>
    /// <param name="appUrl">The address of the app.</param>
    /// <param name="localPath">A path of the app, with or without a query.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    ValueTask<Uri> UriOfAsync(TenantId tenant, Uri appUrl, string localPath, CancellationToken cancellationToken);
}
