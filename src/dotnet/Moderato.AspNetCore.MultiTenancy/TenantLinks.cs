using Microsoft.Extensions.Options;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>Links into a tenant from outside a request of that tenant (a mail, a job, the page after signing in).
/// Within a request the path base has the tenant already: <c>LinkGenerator</c> and <c>~/</c> need nothing.
/// Scoped.</summary>
/// <param name="options">The path format.</param>
/// <param name="catalog">The known tenants.</param>
public sealed class TenantLinks(
    IOptions<TenantResolutionOptions> options,
    ITenantCatalog catalog
)
{
    /// <summary><c>/orders</c> → <c>/t/acme/orders</c>, in the app's path format. Unchanged without <c>UsePath</c>, or
    /// when it names a tenant already.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="localPath">A path of the app, with or without a query.</param>
    public string PathOf(TenantSlug tenant, string localPath)
    {
        ArgumentNullException.ThrowIfNull(localPath);
        if (options.Value.PathFormat is not { } text)
            return localPath;

        var format = new TenantPathFormat(text);
        var path = localPath.Split('?', '#')[0];
        return format.TryMatch(path, options.Value.ReservedNames, out _, out _)
            ? localPath
            : format.For(tenant) + localPath;
    }

    /// <summary><see cref="PathOf"/> for a tenant ID; unchanged for a tenant the app does not know.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="localPath">A path of the app, with or without a query.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    public async ValueTask<string> PathOfAsync(
        TenantId tenant,
        string localPath,
        CancellationToken cancellationToken) =>
        await catalog.FindAsync(tenant, cancellationToken) is { } known ? PathOf(known.Slug, localPath) : localPath;
}
