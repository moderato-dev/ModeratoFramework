using Microsoft.Extensions.Options;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy.AspNetCore;

/// <summary>Links into a tenant from outside a request of that tenant (a mail, a job, the page after signing in).
/// Within a request the path base has the tenant already: <c>LinkGenerator</c> and <c>~/</c> need nothing.
/// Scoped.</summary>
/// <param name="options">The path format.</param>
/// <param name="catalog">The known tenants.</param>
public sealed class TenantLinks(
    IOptions<TenantResolutionOptions> options,
    ITenantCatalog catalog
) : ITenantLinks
{
    /// <summary><c>/orders</c> → <c>/t/acme/orders</c>, in the app's path format. Unchanged without <c>UsePath</c>, or
    /// when it names a tenant already; with <c>/{tenant}</c>, where any first segment could be one, only when it names
    /// <paramref name="tenant"/>.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="localPath">A path of the app, with or without a query.</param>
    public string PathOf(TenantSlug tenant, string localPath)
    {
        ArgumentNullException.ThrowIfNull(localPath);
        if (options.Value.PathFormat is not { } text)
            return localPath;

        var format = new TenantPathFormat(text);
        return SlugIn(format, localPath) is { } slug && (!format.IsTenantFirst || slug == tenant.Value)
            ? localPath
            : format.For(tenant) + localPath;
    }

    /// <summary><see cref="PathOf"/> for a tenant ID; unchanged for a tenant the app does not know, and for a path that
    /// names another known tenant.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="localPath">A path of the app, with or without a query.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    public async ValueTask<string> PathOfAsync(
        TenantId tenant,
        string localPath,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(localPath);
        if (await catalog.FindAsync(tenant, cancellationToken) is not { } known)
            return localPath;

        var path = PathOf(known.Slug, localPath);
        return path != localPath && await NamesKnownTenantAsync(localPath, cancellationToken) ? localPath : path;
    }

    /// <inheritdoc />
    public async ValueTask<Uri> UriOfAsync(
        TenantId tenant,
        Uri appUrl,
        string localPath,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(appUrl);
        var url = new Uri(appUrl, await PathOfAsync(tenant, localPath, cancellationToken));
        return options.Value.PathFormat is null
            && options.Value.BaseDomains.Contains(appUrl.Host, StringComparer.OrdinalIgnoreCase)
            && await catalog.FindAsync(tenant, cancellationToken) is { } known
                ? new UriBuilder(url) { Host = $"{known.Slug.Value}.{appUrl.Host}" }.Uri
                : url;
    }

    private async ValueTask<bool> NamesKnownTenantAsync(string localPath, CancellationToken cancellationToken) =>
        options.Value.PathFormat is { } text
        && SlugIn(new TenantPathFormat(text), localPath) is { } named
        && TenantSlug.TryParse(named, null, out var slug)
        && await catalog.FindBySlugAsync(slug, cancellationToken) is not null;

    private string? SlugIn(TenantPathFormat format, string localPath) =>
        format.TryMatch(localPath.Split('?', '#')[0], options.Value.ReservedNames, out var slug, out _) ? slug : null;
}
