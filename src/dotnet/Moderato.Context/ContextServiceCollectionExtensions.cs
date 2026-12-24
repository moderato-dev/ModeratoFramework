using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Moderato.Context;

/// <summary>Registers the context propagation.</summary>
public static class ContextServiceCollectionExtensions
{
    /// <summary>Adds <see cref="IContextPropagator"/>, <see cref="ICurrentUser"/> (<see cref="CurrentUserAccessor"/>),
    /// <see cref="ICurrentOrigin"/> (<see cref="CurrentOriginAccessor"/>) and the built-in carriers, in this order:
    /// trace context, culture, user, origin. All scoped. Safe to call more than once.</summary>
    /// <param name="services">The services.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddModeratoContext(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddScoped<IContextPropagator>(
            provider => new ContextPropagator(provider.GetServices<IContextCarrier>()));
        services.TryAddScoped<CurrentUserAccessor>();
        services.TryAddScoped<ICurrentUser>(provider => provider.GetRequiredService<CurrentUserAccessor>());
        services.TryAddScoped<CurrentOriginAccessor>();
        services.TryAddScoped<ICurrentOrigin>(provider => provider.GetRequiredService<CurrentOriginAccessor>());
        return services
            .AddContextCarrier(_ => new TraceContextCarrier())
            .AddContextCarrier(_ => new CultureContextCarrier())
            .AddContextCarrier(provider => new UserContextCarrier(provider.GetRequiredService<ICurrentUser>()))
            .AddContextCarrier(
                provider => new OriginContextCarrier(provider.GetRequiredService<ICurrentOrigin>()));
    }

    /// <summary>Adds a carrier (scoped) after the ones already added; adding the same carrier type again changes
    /// nothing.</summary>
    /// <typeparam name="TCarrier">The carrier.</typeparam>
    /// <param name="services">The services.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddContextCarrier<TCarrier>(this IServiceCollection services)
        where TCarrier : class, IContextCarrier
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddEnumerable(ServiceDescriptor.Scoped<IContextCarrier, TCarrier>());
        return services;
    }

    /// <summary>Adds a carrier (scoped) created by <paramref name="factory"/>; adding the same carrier type again
    /// changes nothing.</summary>
    /// <typeparam name="TCarrier">The carrier.</typeparam>
    /// <param name="services">The services.</param>
    /// <param name="factory">Creates the carrier from the scope's services.</param>
    public static IServiceCollection AddContextCarrier<TCarrier>(
        this IServiceCollection services,
        Func<IServiceProvider, TCarrier> factory)
        where TCarrier : class, IContextCarrier
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(factory);

        services.TryAddEnumerable(ServiceDescriptor.Scoped<IContextCarrier, TCarrier>(factory));
        return services;
    }

    /// <summary>Adds a gate (scoped) created by <paramref name="factory"/>; adding the same gate type again changes
    /// nothing.</summary>
    /// <typeparam name="TGate">The gate.</typeparam>
    /// <param name="services">The services.</param>
    /// <param name="factory">Creates the gate from the scope's services.</param>
    public static IServiceCollection AddContextGate<TGate>(
        this IServiceCollection services,
        Func<IServiceProvider, TGate> factory)
        where TGate : class, IContextGate
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(factory);

        services.TryAddEnumerable(ServiceDescriptor.Scoped<IContextGate, TGate>(factory));
        return services;
    }
}
