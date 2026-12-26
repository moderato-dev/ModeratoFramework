using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>Chooses how requests name their tenant: one or more, no default (ADR-0064). With the cookie BFF also
/// <c>UseSessionChoice()</c> (<c>Moderato.AspNetCore.Bff</c>).</summary>
public sealed class TenantResolutionBuilder
{
    internal TenantResolutionBuilder(IServiceCollection services) => Services = services;

    /// <summary>The services, for the resolvers of other packages.</summary>
    public IServiceCollection Services { get; }

    /// <summary>The slug in the path: <c>/t/acme/orders</c>. The app itself sees <c>/orders</c> on path base
    /// <c>/t/acme</c>, so pages, API, sign-in and generated links all stay in the tenant.</summary>
    /// <param name="format">Whole segments with <c>{tenant}</c> once: <c>/t/{tenant}</c>, <c>/org/{tenant}</c>,
    /// <c>/{tenant}</c>.</param>
    public TenantResolutionBuilder UsePath(string format)
    {
        ArgumentNullException.ThrowIfNull(format);

        _ = new TenantPathFormat(format);
        Services.Configure<TenantResolutionOptions>(options => options.PathFormat = format);
        return UseResolver<PathTenantResolver>();
    }

    /// <summary>The slug as subdomain: <c>acme.app.com</c>. A host name outside <paramref name="baseDomains"/>, and a
    /// base domain itself, names no tenant.</summary>
    /// <param name="baseDomains">The domains the tenants are under: <c>app.com</c>, locally <c>localhost</c>.</param>
    public TenantResolutionBuilder UseSubdomain(params string[] baseDomains)
    {
        ArgumentNullException.ThrowIfNull(baseDomains);
        if (baseDomains.Length == 0 || baseDomains.Any(domain => Uri.CheckHostName(domain) == UriHostNameType.Unknown))
        {
            throw new ArgumentException(
                "Name the domains the tenants are under, without scheme and port: app.com, localhost.",
                nameof(baseDomains));
        }

        Services.Configure<TenantResolutionOptions>(options =>
        {
            foreach (var domain in baseDomains)
                options.BaseDomains.Add(domain);
        });
        return UseResolver<SubdomainTenantResolver>();
    }

    /// <summary>The tenant ID in the header <c>tenant-id</c>, for API and service calls.</summary>
    public TenantResolutionBuilder UseHeader() => UseResolver<HeaderTenantResolver>();

    /// <summary>The tenant ID in the claim <see cref="TenantResolutionOptions.ClaimType"/>, set by the identity
    /// provider. In a browser every tab is then in the same tenant.</summary>
    public TenantResolutionBuilder UseClaim()
    {
        Services.Configure<TenantResolutionOptions>(options => options.IsTenantInSession = true);
        return UseResolver<ClaimTenantResolver>();
    }

    /// <summary>A resolver of the app.</summary>
    /// <typeparam name="TResolver">The resolver; scoped.</typeparam>
    public TenantResolutionBuilder UseResolver<TResolver>()
        where TResolver : class, ITenantResolver
    {
        Services.TryAddEnumerable(ServiceDescriptor.Scoped<ITenantResolver, TResolver>());
        return this;
    }
}
