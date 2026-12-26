using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.Extensions.Options;
using Moderato.Context;

namespace Moderato.MultiTenancy.AspNetCore;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class PathTenantResolver(
    IOptions<TenantResolutionOptions> options
) : ITenantResolver
{
    public bool IsAddress => true;

    public ValueTask<TenantReference?> ResolveAsync(HttpContext context, CancellationToken cancellationToken)
    {
        if (context.Features.Get<TenantPathFeature>() is not { } path)
            return ValueTask.FromResult<TenantReference?>(null);

        var request = context.Request;
        var format = new TenantPathFormat(options.Value.PathFormat!);
        return ValueTask.FromResult<TenantReference?>(TenantReference.BySlug(
            path.Slug,
            slug => UriHelper.BuildRelative(
                path.RootPathBase.Add(format.For(slug)),
                request.Path,
                request.QueryString)));
    }
}

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class SubdomainTenantResolver(
    IOptions<TenantResolutionOptions> options
) : ITenantResolver
{
    public bool IsAddress => true;

    public ValueTask<TenantReference?> ResolveAsync(HttpContext context, CancellationToken cancellationToken) =>
        ValueTask.FromResult(Find(context.Request));

    private TenantReference? Find(HttpRequest request)
    {
        var host = request.Host.Host;
        // The longest first: acme.dev.localhost is tenant acme when dev.localhost is a base domain too.
        foreach (var domain in options.Value.BaseDomains.OrderByDescending(domain => domain.Length))
        {
            if (!host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase))
                continue;

            var name = host[..^(domain.Length + 1)];
            if (options.Value.ReservedNames.Contains(name))
                return null;

            return TenantReference.BySlug(
                name,
                slug => UriHelper.BuildAbsolute(
                    request.Scheme,
                    request.Host.Port is { } port
                        ? new HostString($"{slug.Value}.{domain}", port)
                        : new HostString($"{slug.Value}.{domain}"),
                    request.PathBase,
                    request.Path,
                    request.QueryString));
        }

        return null;
    }
}

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class HeaderTenantResolver : ITenantResolver
{
    public ValueTask<TenantReference?> ResolveAsync(HttpContext context, CancellationToken cancellationToken) =>
        ValueTask.FromResult(
            context.Request.Headers.TryGetValue(ContextHeaders.TenantId, out var id)
                ? TenantReference.ById(id.ToString())
                : null);
}

// A token for several tenants names none of them for this request: another resolver does.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class ClaimTenantResolver(
    IOptions<TenantResolutionOptions> options
) : ITenantResolver
{
    public ValueTask<TenantReference?> ResolveAsync(HttpContext context, CancellationToken cancellationToken) =>
        ValueTask.FromResult(
            context.User.FindAll(options.Value.ClaimType).Take(2).ToList() is [var only]
                ? TenantReference.ById(only.Value)
                : null);
}
