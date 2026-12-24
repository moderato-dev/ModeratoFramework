using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.Units.Primitives;

namespace Moderato.AspNetCore.Units;

/// <summary>Chooses how requests name their unit, no default (ADR-0065).</summary>
public sealed class UnitResolutionBuilder
{
    internal UnitResolutionBuilder(IServiceCollection services) => Services = services;

    /// <summary>The services.</summary>
    public IServiceCollection Services { get; }

    /// <summary>The slugs in the path, after the tenant: <c>/t/acme/w/core/p/studio/items</c>. The app itself sees
    /// <c>/items</c>, so pages, API and generated links all stay in the unit. A path may stop at a higher level:
    /// <c>/w/core/settings</c>.</summary>
    /// <typeparam name="TUnit">The unit type of the lowest level.</typeparam>
    /// <param name="format">Every level once, highest first, each after a fixed segment; the placeholder is the unit
    /// type in camelCase: <c>/w/{workspace}/p/{project}</c>. Call it again for another branch of unit types.</param>
    /// <exception cref="ArgumentException">The format does not name every level that way.</exception>
    public UnitResolutionBuilder UsePath<TUnit>(string format)
        where TUnit : Unit
    {
        ArgumentNullException.ThrowIfNull(format);

        var parsed = new UnitPathFormat(format, typeof(TUnit));
        Services.Configure<UnitResolutionOptions>(options => options.Formats.Add(parsed));
        return this;
    }

    /// <summary>A resolver of the app.</summary>
    /// <typeparam name="TResolver">The resolver; scoped.</typeparam>
    public UnitResolutionBuilder UseResolver<TResolver>()
        where TResolver : class, IUnitResolver
    {
        Services.TryAddEnumerable(ServiceDescriptor.Scoped<IUnitResolver, TResolver>());
        return this;
    }

    /// <summary>The breadcrumb lists the units of this type on which the user has <paramref name="permission"/>. A type
    /// without it has no list, and a user who opens such a unit gets no breadcrumb.</summary>
    /// <typeparam name="TUnit">The unit type.</typeparam>
    /// <param name="permission">The permission, e.g. at least read.</param>
    public UnitResolutionBuilder ListWith<TUnit>(string permission)
        where TUnit : Unit
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(permission);
        Services.Configure<UnitResolutionOptions>(options => options.ListPermissions[typeof(TUnit)] = permission);
        return this;
    }
}
